import assert from 'node:assert/strict';
import { once } from 'node:events';
import { readFile } from 'node:fs/promises';
import { createServer } from 'node:http';
import { test } from 'node:test';
import packagedChromium from '@sparticuz/chromium';
import { chromium } from 'playwright-core';

const expected = new URL('../fixtures/homepage-v1.json', import.meta.url);
const assets = new URL('./dist/recipient/browser/', import.meta.url);
const contentTypes = {
  html: 'text/html',
  js: 'application/javascript',
  css: 'text/css',
  woff2: 'font/woff2',
};

test('homepage fits the approved paper layout and preserves usable links on phones and in print', async () => {
  const bundle = await readFile(expected);
  const server = createServer(async (request, response) => {
    try {
      const path = request.url === '/' ? '/index.html' : request.url;
      if (!/^\/(?:media\/)?[a-zA-Z0-9.-]+$/.test(path)) {
        response.writeHead(404).end();
        return;
      }
      const content = await readFile(new URL(path.slice(1), assets));
      response.writeHead(200, { 'Content-Type': contentTypes[path.split('.').pop()] }).end(content);
    } catch {
      response.writeHead(404).end();
    }
  }).listen(0, '127.0.0.1');
  try {
    await once(server, 'listening');
    const browser = await chromium.launch({
      executablePath: await packagedChromium.executablePath(),
    });
    try {
      const page = await browser.newPage({ viewport: { width: 1280, height: 900 } });
      page.setDefaultTimeout(15_000);
      await page.route('**/v1/public/resume', async (route) => {
        const api = process.env.TAILORFOLIO_PUBLIC_CHECK_API;
        if (api) {
          const response = await route.fetch({ url: new URL('/v1/public/resume', api).href });
          assert.deepEqual(await response.json(), JSON.parse(bundle));
          await route.fulfill({ response });
        } else {
          await route.fulfill({ contentType: 'application/json', body: bundle });
        }
      });
      await page.goto('http://127.0.0.1:' + server.address().port);
      const main = page.getByRole('main');
      const name = main.getByRole('heading', { level: 1 });
      await name.waitFor();
      assert.equal(await name.count(), 1);
      const sections = main.getByRole('heading', { level: 2 });
      assert.deepEqual(
        await sections.allTextContents().then((texts) => texts.map((text) => text.trim())),
        [
          'Summary',
          'Experience',
          'Projects',
          'Skills',
          'Achievements',
          'Certifications',
          'Education',
        ],
      );

      const experience = main.getByRole('heading', { name: 'Experience', exact: true });
      const skills = main.getByRole('heading', { name: 'Skills', exact: true });
      async function checkColumns() {
        // The approved sidebar may start on a later page when the main column overflows.
        assert.ok((await skills.boundingBox()).x > (await experience.boundingBox()).x);
        for (const heading of [experience, skills]) {
          const offset = await heading.evaluate(
            (element) =>
              element.getBoundingClientRect().top -
              element.closest('.columns').getBoundingClientRect().top,
          );
          assert.ok(Math.abs(offset) < 1);
        }
      }
      const papers = main.locator('.print-pages.fitted .paper');
      assert.equal(await papers.count(), 2);
      await checkColumns();

      const links = main.getByRole('link');
      const labels = [
        'Accounting Companion',
        'GitHub',
        'LinkedIn',
        'TallyConnector on GitHub',
        'Tally Companion website',
        'SyncTally website',
      ];
      assert.equal(await links.count(), labels.length);
      const destinations = JSON.parse(bundle).document.destinations;
      for (const [index, label] of labels.entries()) {
        const link = links.nth(index);
        assert.equal((await link.textContent()).trim(), label);
        assert.equal(await link.getAttribute('href'), destinations[index].destination);
        await page.keyboard.press('Tab');
        assert.ok(await link.evaluate((element) => element === document.activeElement));
      }
      assert.equal(
        await main.locator('button, input, textarea, select, [contenteditable]').count(),
        0,
      );

      await page.setViewportSize({ width: 320, height: 800 });
      const paper = papers.first();
      assert.ok((await paper.boundingBox()).width <= 320);
      await checkColumns();
      assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));

      await page.setViewportSize({ width: 1280, height: 900 });
      await page.emulateMedia({ media: 'print' });
      assert.equal(await page.getByRole('banner').isVisible(), false);
      await checkColumns();
      assert.equal(await links.count(), labels.length);
    } finally {
      await browser.close();
    }
  } finally {
    await new Promise((resolve) => server.close(resolve));
  }
});
