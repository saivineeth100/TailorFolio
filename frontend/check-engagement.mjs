import assert from 'node:assert/strict';
import { test } from 'node:test';
import { openPage, packagedOrigin, openTrackedRevision, loadReport } from './delivery-browser.mjs';
import { launchPrintBrowser } from './print-runtime.mjs';

function metric(report, name) {
  return report.locator('.metrics').getByText(name, { exact: true }).locator('..').locator('dd');
}

async function expectMetrics(report, counts) {
  for (const [name, value] of Object.entries(counts)) {
    assert.equal(await metric(report, name).innerText(), String(value), name);
  }
}

async function checkFilters(page, report) {
  const toggle = report.getByRole('button', { name: 'Filters', exact: true });
  const copy = report.getByLabel('Delivery copy');
  const placement = report.getByRole('combobox', { name: 'Link placement', exact: true });
  await toggle.click();
  assert.equal(await placement.isDisabled(), true);
  await copy.selectOption({ index: 1 });
  await placement.locator('option').nth(2).waitFor({ state: 'attached' });
  const counts = [];
  for (const index of [1, 2]) {
    await placement.selectOption({ index });
    await loadReport(page, 'Apply filters');
    assert.equal(await report.locator('.placements li').count(), 1);
    counts.push(await metric(report, 'Requests').innerText());
    await toggle.click();
  }
  assert.deepEqual(counts.sort(), ['0', '1']);
  await placement.selectOption({ index: 0 });
  const classification = report.getByLabel('Link classification');
  for (const label of ['Likely human', 'Suspected automation', 'Unknown']) {
    await classification.selectOption({ label });
    await loadReport(page, 'Apply filters');
    await expectMetrics(report, { Requests: label === 'Unknown' ? 1 : 0, 'Viewer starts': 1 });
    await toggle.click();
  }
  await classification.waitFor();
  await classification.press('Escape');
  await report.locator('.scope').filter({ hasText: 'Unknown' }).waitFor();
  await loadReport(page, 'Clear filters');
  assert.equal(await report.locator('.placements li').count(), 2);
  assert.equal(
    await report.getByRole('button', { name: '30 days' }).getAttribute('aria-pressed'),
    'true',
  );
}

// The packaged worker processes check-delivery's queued requests between these browser sessions.
test('dashboard shows processed activity on desktop and mobile and keeps disabled history', async () => {
  const origin = packagedOrigin();
  const browser = await launchPrintBrowser();
  try {
    const unexpected = [];
    const page = await openPage(browser, origin, unexpected);
    await page.setViewportSize({ width: 1440, height: 900 });
    await openTrackedRevision(page, origin);
    const button = (name) => page.getByRole('button', { name, exact: true });
    const web = await page.getByRole('link', { name: 'Open web link' }).getAttribute('href');
    const totals = {
      'Page requests': 1,
      'Pixel requests': 1,
      'Visible navigations': 1,
      'First views': 0,
      'Viewer starts': 1,
      'Distinct pages shown': 2,
      'Explicit downloads': 1,
      'Offline opens': 'Unavailable',
      Requests: 1,
      'First clicks': 0,
      'Unknown requests': 1,
      'Suspected automated requests': 0,
    };
    for (const width of [1440, 768, 390, 320]) {
      await page.setViewportSize({ width, height: 900 });
      const report = await loadReport(page, 'View engagement report');
      const panel = page.locator('.report-panel:focus');
      await panel.waitFor();
      const top = Math.round((await panel.boundingBox()).y);
      assert.equal(new URL(page.url()).searchParams.get('view'), 'engagement');
      assert.equal(await page.locator('.review').count(), 0);
      assert.equal(await page.locator('app-fork-editor > header.toolbar').isVisible(), false);
      assert.ok(top >= 0 && top < 80);
      const heading = page.getByRole('heading', { name: 'Engagement report' });
      const bounds = await heading.boundingBox();
      assert.ok(bounds.y >= 0 && bounds.y + bounds.height <= 900);
      await report.getByText(/Insufficient classification evidence/).waitFor();
      assert.equal(await report.getByText(/awaiting classification/).count(), 0);
      assert.equal(await report.locator('.main-count').count(), 3);
      assert.equal(await metric(report, 'Offline opens').count(), 0);
      await button('Show breakdown').press('Enter');
      await expectMetrics(report, totals);
      const bars = await report
        .locator('.bar span')
        .evaluateAll((items) => items.map((item) => item.style.width));
      assert.deepEqual(bars.sort(), ['0%', '100%']);
      const link = report.locator('.placements summary').first();
      await link.press('Enter');
      await report.locator('details[open]').getByText('Unknown requests').waitFor();
      await link.press('Enter');
      await loadReport(page, '30 days');
      assert.equal(await button('30 days').getAttribute('aria-pressed'), 'true');
      await expectMetrics(report, totals);
      assert.equal(
        await page.evaluate(() => document.documentElement.scrollWidth > innerWidth),
        false,
      );
      const columns = await report
        .locator('.metrics section')
        .evaluateAll(
          (items) => new Set(items.map((item) => item.getBoundingClientRect().left)).size,
        );
      assert.equal(columns, width >= 768 ? 3 : 1);
      await checkFilters(page, report);
      await button('Hide breakdown').click();
      await button('Back to sharing').click();
      await page.locator('#sharing-title:focus').waitFor();
    }
    const report = await loadReport(page, 'View engagement report');
    await button('Filters').click();
    const through = report.getByLabel('Through');
    const end = await through.inputValue();
    await through.fill('2000-01-01');
    await button('Apply filters').click();
    await report
      .getByRole('alert')
      .filter({ hasText: /Enter a time zone/ })
      .waitFor();
    await through.fill(end);
    await report.getByLabel('Time zone').fill('America/Los_Angeles');
    await loadReport(page, 'Apply filters');
    await report.locator('.dates').filter({ hasText: 'America/Los_Angeles' }).waitFor();
    await button('Show breakdown').click();
    await expectMetrics(report, totals);
    await button('Back to sharing').click();
    await button('More').click();
    await button('Delivery settings').click();
    await button('Turn off measurement').click();
    await page.getByText('Measurement turned off', { exact: true }).waitFor();
    const guest = await openPage(browser, origin, unexpected);
    const [notice] = await Promise.all([
      guest.waitForResponse((response) => response.url().endsWith('/measurement')),
      guest.goto(new URL(web, origin).href),
    ]);
    assert.equal(notice.status(), 404);
    await guest.locator('a[data-resume-link]').first().waitFor();
    assert.equal(await guest.getByRole('button', { name: 'Allow measurement' }).count(), 0);
    await loadReport(page, 'View engagement report');
    await button('Show breakdown').click();
    await report.getByText(/Measurement disabled/).waitFor();
    await expectMetrics(report, totals);
    assert.deepEqual(unexpected, []);
  } finally {
    await browser.close();
  }
});
