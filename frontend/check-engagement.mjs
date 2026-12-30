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
  const copy = report.getByLabel('Delivery copy');
  await copy.selectOption({ index: 1 });
  const placement = report.getByRole('combobox', { name: 'Link placement', exact: true });
  await placement.locator('option').nth(2).waitFor({ state: 'attached' });
  const counts = [];
  for (const index of [1, 2]) {
    await placement.selectOption({ index });
    await loadReport(page);
    assert.equal(await report.locator('.placements li').count(), 1);
    counts.push(await metric(report, 'Requests').innerText());
  }
  assert.deepEqual(counts.sort(), ['0', '1']);
  await placement.selectOption({ index: 0 });
  const classification = report.getByLabel('Link classification');
  for (const label of ['Likely human', 'Suspected automation', 'Unknown']) {
    await classification.selectOption({ label });
    await loadReport(page);
    await expectMetrics(report, { Requests: label === 'Unknown' ? 1 : 0, 'Viewer starts': 1 });
  }
  await classification.selectOption({ index: 0 });
  await copy.selectOption({ index: 0 });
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
    for (const width of [1440, 390, 320]) {
      await page.setViewportSize({ width, height: 900 });
      await button('View engagement report').click();
      await page.locator('.report-panel:focus').waitFor();
      const heading = page.getByRole('heading', { name: 'Engagement report' });
      const bounds = await heading.boundingBox();
      assert.ok(bounds.y >= 0 && bounds.y + bounds.height <= 900);
      const report = await loadReport(page);
      await report.getByText(/Insufficient classification evidence/).waitFor();
      assert.equal(await report.getByText(/awaiting classification/).count(), 0);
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
      assert.equal(columns, width === 1440 ? 3 : 1);
      await checkFilters(page, report);
      await button('Back to sharing').click();
      await page.locator('#review-heading:focus').waitFor();
    }
    const report = page.getByRole('region', { name: 'Engagement report' });
    const until = report.getByLabel('Until (end excluded)');
    const end = await until.inputValue();
    await until.fill(await report.getByLabel('From', { exact: true }).inputValue());
    await button('Load report').click();
    await report
      .getByRole('alert')
      .filter({ hasText: /Enter a time zone/ })
      .waitFor();
    await until.fill(end);
    await report.getByLabel('Time zone').fill('America/Los_Angeles');
    await loadReport(page);
    await report.getByText(/Report for .*America\/Los_Angeles/).waitFor();
    await expectMetrics(report, totals);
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
    await loadReport(page);
    await report.getByText(/Measurement disabled/).waitFor();
    await expectMetrics(report, totals);
    assert.deepEqual(unexpected, []);
  } finally {
    await browser.close();
  }
});
