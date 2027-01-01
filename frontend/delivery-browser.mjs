import assert from 'node:assert/strict';

export function packagedOrigin() {
  const origin = new URL(process.env.DELIVERY_ORIGIN);
  assert.equal(origin.hostname, 'localhost', 'The packaged host must be on loopback');
  origin.hostname = '127.0.0.1';
  return origin;
}

// Supply the production SPA exactly where Nginx would. API requests go to the
// packaged host, including cookies, CSRF checks and recipient authorization.
export async function openPage(browser, origin, unexpectedOrigins) {
  const page = await browser.newPage({ serviceWorkers: 'block' });
  page.setDefaultTimeout(20_000);
  const assets = new URL('./dist/editor/browser/', import.meta.url);
  await page.route('**/*', (route) => {
    const url = new URL(route.request().url());
    if (url.origin !== origin.origin) {
      unexpectedOrigins.push(url.origin);
      return route.abort();
    }
    if (/^\/(?:admin(?:\/(?:editor|users))?\/?|(?:r|viewer)\/[a-f0-9]{64}\/?)?$/.test(url.pathname))
      return route.fulfill({ path: new URL('index.html', assets).pathname });
    if (
      /^\/(?:media\/|pdfjs\/(?:wasm\/)?)?[a-zA-Z0-9_.-]+\.(?:js|mjs|css|woff2|wasm|svg|ico)$/.test(
        url.pathname,
      )
    )
      return route.fulfill({ path: new URL(url.pathname.slice(1), assets).pathname });
    return route.continue();
  });
  return page;
}

export const trackingTitle = 'Measured project resume';

// Design stays mounted when the review dialog opens. Each preview has its own print control.
export async function waitForPrint(page, preview) {
  await page
    .getByRole('region', { name: preview, exact: true })
    .getByRole('button', { name: 'Print resume', exact: true })
    .waitFor();
}

export async function openTrackedRevision(page, origin) {
  await page.goto(new URL('/admin/editor/', origin).href);
  await page.getByLabel('Email', { exact: true }).fill('demo@user.com');
  await page.getByLabel('Password', { exact: true }).fill('Demo@123456');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await page.getByRole('button', { name: trackingTitle, exact: true }).click();
  await page.getByRole('button', { name: 'Review and sharing' }).click();
  await page.getByRole('button', { name: /^Revision 1/ }).click();
  await waitForPrint(page, 'Reviewed paper preview');
  await page.getByRole('button', { name: 'Manage sharing' }).click();
}

export async function loadReport(page, action = /^(Load report|Refresh)$/) {
  const report = page.getByRole('region', { name: 'Engagement report' });
  const controls = action === 'View engagement report' ? page : report;
  const [response] = await Promise.all([
    page.waitForResponse((r) => new URL(r.url()).pathname.endsWith('/engagement')),
    controls.getByRole('button', { name: action, exact: true }).click(),
  ]);
  assert.equal(response.status(), 200);
  await report
    .getByRole('status')
    .filter({ hasText: /Updated/ })
    .waitFor();
  return report;
}
