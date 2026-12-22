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
      if (pathname.startsWith('/admin/')) {
        const asset = request.isNavigationRequest() ? 'index.html' : pathname.split('/').pop();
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
    await button('Education').click();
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
