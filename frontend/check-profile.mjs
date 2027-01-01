import assert from 'node:assert/strict';
import { test } from 'node:test';
import packagedChromium from '@sparticuz/chromium';
import { chromium } from 'playwright-core';

test('mobile profile keeps save and retry visible while editing the last field', async () => {
  const browser = await chromium.launch({
    executablePath: await packagedChromium.executablePath(),
  });
  try {
    const viewport = { width: 360, height: 800 };
    const page = await browser.newPage({ viewport });
    page.setDefaultTimeout(5000);
    const responses = new Map([
      ['/v1/auth/session', { userId: 'owner', roles: ['User'] }],
      ['/v1/auth/csrf', { token: 'fixture' }],
      ['/v1/workspaces/current', { id: 'w' }],
      ['/v1/workspaces/w/profile', { ownerId: 'owner', entries: [], next: null }],
    ]);
    let attempts = 0;
    await page.route('**/*', (route) => {
      const request = route.request();
      const { pathname } = new URL(request.url());
      if (request.isNavigationRequest() || /^\/(?:media\/)?[\w.-]+$/.test(pathname)) {
        const asset = request.isNavigationRequest() ? 'index.html' : pathname.slice(1);
        return route.fulfill({ path: 'dist/editor/browser/' + asset });
      }
      if (pathname === '/v1/access/editor') return route.fulfill({ status: 204 });
      if (pathname === '/v1/workspaces/w/profile' && request.method() === 'POST') {
        if (++attempts === 1) return route.fulfill({ status: 503 });
        return route.fulfill({ json: { id: request.postDataJSON().id, version: 1 } });
      }
      return responses.has(pathname)
        ? route.fulfill({ json: responses.get(pathname) })
        : route.abort();
    });
    await page.goto('http://localhost/admin/editor/');
    const button = (name) => page.getByRole('button', { name });
    await button(/^Master profile$/).click();
    await page
      .getByLabel('Profile section', { exact: true })
      .selectOption({ label: 'Education (0)' });
    const notes = page.locator('[name=notes]');
    await notes.fill('Synthetic note');
    await notes.evaluate((field) => field.scrollIntoView({ block: 'center' }));
    const status = page.locator('app-profile-forms header [role=status]');
    const header = page.locator('app-profile-forms header');
    async function checkControls(message, action) {
      await status.getByText(message, { exact: true }).waitFor();
      assert.ok((await notes.boundingBox()).y >= (await header.boundingBox()).height);
      for (const control of [status, button(action), notes]) {
        const box = await control.boundingBox();
        assert.ok(
          box &&
            box.y >= 0 &&
            box.y + box.height <= viewport.height &&
            box.x >= 0 &&
            box.x + box.width <= viewport.width,
          control.toString() + ' outside viewport',
        );
      }
      assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    }
    await checkControls(/Unsaved changes/, 'Save profile');
    await button('Save profile').click();
    await checkControls(/Couldn't save/, 'Retry save');
    await button('Retry save').click();
    await checkControls('Saved', 'Save profile');
    assert.equal(await notes.inputValue(), 'Synthetic note');
  } finally {
    await browser.close();
  }
});

test('mobile resume library creates, copies, reopens, and clears private covers on account change', async () => {
  const browser = await chromium.launch({
    executablePath: await packagedChromium.executablePath(),
  });
  try {
    const page = await browser.newPage({
      viewport: { width: 320, height: 800 },
      isMobile: true,
      hasTouch: true,
    });
    page.setDefaultTimeout(12000);
    const initial = '/v1/workspaces/w';
    const resumes = initial + '/resumes';
    const created = '2026-12-26T00:00:00Z';
    const original = 'Synthetic portfolio introduction';
    const drafts = [];
    let workspace = 'w';
    let signedIn = true;
    let creation;
    let copy;
    await page.route('**/*', (route) => {
      const request = route.request();
      const path = new URL(request.url()).pathname;
      const post = request.method() === 'POST';
      if (request.isNavigationRequest() || /^\/(?:media\/)?[\w.-]+$/.test(path)) {
        const asset = request.isNavigationRequest() ? 'index.html' : path.slice(1);
        return route.fulfill({ path: 'dist/editor/browser/' + asset });
      }
      if (path === '/v1/access/editor') return route.fulfill({ status: signedIn ? 204 : 401 });
      if (path === '/v1/auth/csrf') return route.fulfill({ json: { token: 'fixture' } });
      if (path === '/v1/auth/session')
        return route.fulfill({ json: { userId: workspace, roles: ['User'] } });
      if (path === '/v1/auth/logout') {
        signedIn = false;
        return route.fulfill({ status: 204 });
      }
      if (path === '/v1/auth/login') {
        workspace = 'other';
        signedIn = true;
        return route.fulfill({ status: 204 });
      }
      if (path === '/v1/workspaces/current') return route.fulfill({ json: { id: workspace } });
      if (path === '/v1/workspaces/' + workspace + '/profile') {
        return route.fulfill({ json: { ownerId: workspace, entries: [], next: null } });
      }
      if (path === '/v1/workspaces/other/resumes') {
        return route.fulfill({ json: { drafts: [], next: null } });
      }
      if ([initial + '/context/jobs', initial + '/context/evidence'].includes(path)) {
        assert.equal(post, false);
        return route.fulfill({ json: [] });
      }
      if (path === initial + '/context/vocabulary') {
        return route.fulfill({ json: { version: 0, value: { terms: [], tags: [] } } });
      }
      if (path === resumes && !post) return route.fulfill({ json: { drafts, next: null } });
      if (path === resumes && post) {
        const draft = request.postDataJSON();
        assert.equal(draft.application, null);
        assert.deepEqual(draft.originalText, [original]);
        assert.deepEqual(draft.selections, []);
        if (!creation) {
          creation = draft;
          return route.fulfill({ status: 503 });
        }
        assert.deepEqual(draft, creation);
        drafts.push({ id: draft.requestId, version: 1, title: draft.title, created });
        return route.fulfill({ json: { id: draft.requestId, version: 1 } });
      }
      const resource = drafts.find(
        ({ id }) => path === resumes + '/' + id || path.startsWith(resumes + '/' + id + '/'),
      );
      if (resource) {
        if (path.endsWith('/fork')) {
          const draft = request.postDataJSON();
          assert.equal(draft.expectedVersion, resource.version);
          if (!copy) {
            copy = draft;
            return route.fulfill({ status: 503 });
          }
          assert.deepEqual(draft, copy);
          drafts.push({ id: draft.requestId, version: 1, title: draft.title, created });
          return route.fulfill({ json: { id: draft.requestId, version: 1 } });
        }
        if (path.endsWith('/design/cover')) {
          assert.equal(workspace, 'w');
          return route.fulfill({
            json: {
              version: resource.version,
              layout: null,
              document: {
                page: {},
                destinations: [],
                root: {
                  handle: 'root',
                  role: 'Document',
                  style: {},
                  children: [
                    { handle: 'title', role: 'Text', text: original, style: {}, children: [] },
                  ],
                },
              },
            },
          });
        }
        return route.fulfill({
          json: {
            draft: resource,
            fields: [
              {
                target: {
                  item: { draft: { workspace, value: resource.id }, value: resource.id },
                  key: { value: 'text' },
                },
                source: null,
                baseText: original,
                replacement: null,
                hidden: false,
                locked: false,
                review: null,
                sourceUnavailable: false,
                allowsWording: true,
              },
            ],
            preferences: { pinned: [], preferred: [], excluded: [] },
          },
        });
      }
      return route.fulfill({ status: 404 });
    });

    await page.goto('http://localhost/admin/editor/');
    const button = (name) => page.getByRole('button', { name, exact: true });
    await page.getByRole('heading', { name: 'Create your first resume' }).waitFor();
    await button('Create a resume').tap();
    await page.getByRole('radio', { name: 'General resume' }).check();
    await page.getByLabel('Resume title', { exact: true }).fill('Graduate resume');
    await page.getByLabel('Resume-only text (optional)').fill(original);
    await page.getByRole('radio', { name: 'Write from scratch' }).check();
    assert.equal(await page.getByLabel('Text block 1').inputValue(), original);
    await button('+ Add text block').tap();
    await page.getByLabel('Text block 2', { exact: true }).waitFor();
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    await button('Remove text block 2').tap();
    await page.getByRole('radio', { name: 'General resume' }).check();
    await button('Create draft').tap();
    await button('Retry creation').tap();
    await page
      .locator('app-fork-editor')
      .getByRole('heading', { name: 'Graduate resume', exact: true })
      .waitFor();
    await page
      .locator('app-fork-editor')
      .getByRole('button', { name: 'My resumes', exact: true })
      .tap();
    await page.locator('.thumbnail').getByText(original).waitFor();
    await button('Copy draft 1').tap();
    assert.equal(await page.getByLabel('New resume title').inputValue(), 'Graduate resume copy');
    await button('Cancel').tap();
    await button('Copy a draft').tap();
    await button('Create copy').tap();
    await button('Retry copy').tap();
    await page
      .locator('app-fork-editor')
      .getByRole('heading', { name: 'Graduate resume copy', exact: true })
      .waitFor();
    await page
      .locator('app-fork-editor')
      .getByRole('button', { name: 'My resumes', exact: true })
      .tap();
    await button('Graduate resume').tap();
    await page
      .locator('app-fork-editor')
      .getByRole('heading', { name: 'Graduate resume', exact: true })
      .waitFor();
    await page
      .locator('app-fork-editor')
      .getByRole('button', { name: 'My resumes', exact: true })
      .tap();
    assert.ok(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= document.documentElement.clientWidth,
      ),
    );
    assert.equal(drafts.length, 2);

    await button('Sign out').tap();
    await page.getByLabel('Email', { exact: true }).fill('other@example.invalid');
    await page.getByLabel('Password', { exact: true }).fill('fixture-password');
    await button('Sign in').tap();
    await page.getByRole('heading', { name: 'Create your first resume' }).waitFor();
    assert.equal(await page.locator('.thumbnail').count(), 0);
    assert.equal(await button('Graduate resume').count(), 0);
  } finally {
    await browser.close();
  }
});
