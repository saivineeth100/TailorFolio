import assert from 'node:assert/strict';
import { test } from 'node:test';
import packagedChromium from '@sparticuz/chromium';
import { chromium } from 'playwright-core';

test('a saved sample resume opens in Design Studio and reopens at the same version on desktop', async () => {
  const browser = await chromium.launch({
    executablePath: await packagedChromium.executablePath(),
  });
  try {
    const id = '08360b71-32f6-4eb1-9f85-a95813a46fbb';
    const theme = {
      id: 'd95f6751-0e75-4dfd-9aab-e0053e5f51ee',
      version: 1,
      name: 'Company colors',
      tokens: { Accent: { $type: 'color', hex: '#164E70' } },
    };
    const resumes = '/v1/workspaces/w/resumes';
    const studio = '/v1/workspaces/w/design-studio';
    const draft = { id, version: 1, title: 'Studio check', created: '2026-12-26T00:00:00Z' };
    const samples = [
      draft,
      { ...draft, id: '666c80ef-b31b-4a84-abcd-0c7c06b3681d', title: 'Second sample' },
    ];
    let samplesAdded = false;
    let design = {
      schema: 1,
      root: 'document',
      nodes: [
        {
          id: 'document',
          component: 'document',
          componentVersion: 1,
          children: [{ node: 'page', slot: 0 }],
        },
        {
          id: 'page',
          component: 'page-layout',
          componentVersion: 1,
          children: [{ node: 'body', slot: 1 }],
        },
        { id: 'body', component: 'stack', componentVersion: 1, children: [] },
      ],
      unplaced: [],
      theme: null,
    };
    const reference = { draft: id, draftVersion: 1, version: 0 };

    async function open(options) {
      const needsSamples = !samplesAdded;
      const page = await browser.newPage(options);
      page.setDefaultTimeout(10000);
      const responses = new Map([
        ['/v1/auth/session', { userId: 'owner', roles: ['User'] }],
        ['/v1/auth/csrf', { token: 'fixture' }],
        ['/v1/workspaces/current', { id: 'w' }],
        ['/v1/workspaces/w/profile', { ownerId: 'owner', entries: [], next: null }],
        [
          studio + '/library',
          { themes: [theme], templates: [], components: [], records: [], fonts: [] },
        ],
      ]);
      await page.route('**/*', (route) => {
        const request = route.request();
        const { pathname } = new URL(request.url());
        if (pathname.startsWith('/admin/')) {
          const asset = request.isNavigationRequest() ? 'index.html' : pathname.split('/').pop();
          return route.fulfill({ path: 'dist/editor/browser/' + asset });
        }
        if (pathname === '/v1/access/editor') return route.fulfill({ status: 204 });
        if (pathname === resumes)
          return route.fulfill({ json: { drafts: samplesAdded ? samples : [], next: null } });
        if (pathname === resumes + '/sample') {
          assert.equal(request.method(), 'POST');
          assert.equal(request.headers()['x-csrf-token'], 'fixture');
          assert.equal(samplesAdded, false);
          samplesAdded = true;
          return route.fulfill({ json: { drafts: samples, next: null } });
        }
        if (pathname === resumes + '/' + id)
          return route.fulfill({
            json: { draft, fields: [], preferences: { pinned: [], preferred: [], excluded: [] } },
          });
        if (pathname === studio + '/drafts/' + id)
          return route.fulfill({ json: { reference, design, items: [] } });
        if (pathname === studio + '/drafts/' + id + '/preview') {
          const body = request.postDataJSON();
          assert.equal(body.expectedVersion, draft.version);
          const hex = body.design.theme?.id === theme.id ? theme.tokens.Accent.hex : '#244A82';
          return route.fulfill({
            json: {
              owner: {
                root: {
                  handle: 'heading',
                  role: 'Heading',
                  level: 2,
                  text: 'Selected content',
                  style: { HeadingColor: { $type: 'color', hex } },
                  children: [],
                },
                page: {},
                destinations: [],
              },
              ownerReferences: [],
              diagnostics: [],
            },
          });
        }
        if (pathname === resumes + '/' + id + '/design') {
          const body = request.postDataJSON();
          assert.equal(body.expectedVersion, draft.version);
          assert.deepEqual(body.design.theme, { id: theme.id, version: theme.version });
          design = body.design;
          draft.version++;
          reference.draftVersion++;
          reference.version++;
          return route.fulfill({ json: reference });
        }
        return responses.has(pathname)
          ? route.fulfill({ json: responses.get(pathname) })
          : route.abort();
      });
      await page.goto('http://localhost/admin/editor/');
      if (needsSamples) await page.getByRole('button', { name: 'Add sample resumes' }).click();
      await page.getByRole('button', { name: /Studio check/ }).click();
      await page.getByRole('button', { name: 'Design', exact: true }).click();
      await page
        .locator('app-draft-design')
        .getByText('Selected content', { exact: true })
        .waitFor({ state: 'attached' });
      return page;
    }

    const phone = await open({
      viewport: { width: 360, height: 800 },
      isMobile: true,
      hasTouch: true,
    });
    await phone.getByRole('button', { name: 'Themes', exact: true }).tap();
    await phone.getByLabel('Choose a theme').selectOption(theme.id);
    await phone.getByRole('button', { name: 'Apply to this resume' }).tap();
    await phone.getByRole('button', { name: 'Content', exact: true }).tap();
    await phone.getByText('Unsaved design changes. Open Design to save or undo them.').waitFor();
    await phone.getByRole('button', { name: 'Design', exact: true }).tap();
    await phone.getByRole('heading', { name: 'Company themes' }).waitFor();
    const showPreview = phone.getByRole('button', { name: 'Show preview', exact: true });
    assert.equal(await phone.getByRole('heading', { name: 'Selected content' }).count(), 0);
    await showPreview.tap();
    await phone.getByText('Provisional preview of the unsaved design.').waitFor();
    assert.equal(
      await phone
        .getByRole('heading', { name: 'Selected content' })
        .evaluate((node) => getComputedStyle(node).color),
      'rgb(22, 78, 112)',
    );
    assert.ok(await phone.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    await phone.getByRole('button', { name: 'Back to design tools' }).tap();
    await phone.getByRole('heading', { name: 'Company themes' }).waitFor();
    await phone.getByRole('button', { name: 'Save design to resume' }).tap();
    await phone.getByText('Design saved to this resume.', { exact: true }).waitFor();

    const desktop = await open({ viewport: { width: 1200, height: 850 } });
    await desktop.getByRole('button', { name: 'Stack', exact: true }).click();
    const selected = desktop.getByRole('heading', { name: 'Properties for Stack' });
    await selected.waitFor();
    assert.ok(await selected.evaluate((node) => node === document.activeElement));
    assert.ok((await desktop.locator('tf-studio .studio').boundingBox()).width > 900);
    const preview = await desktop.getByRole('region', { name: 'Design preview' }).boundingBox();
    assert.ok(preview.y >= 0 && preview.y + preview.height <= 850);
    await desktop.getByRole('button', { name: 'Themes', exact: true }).click();
    await desktop.getByText(/Applied to this resume.*Company colors/).waitFor();
    assert.equal(reference.version, 1);
    assert.equal(
      await desktop
        .getByRole('heading', { name: 'Selected content' })
        .evaluate((node) => getComputedStyle(node).color),
      'rgb(22, 78, 112)',
    );
  } finally {
    await browser.close();
  }
});
