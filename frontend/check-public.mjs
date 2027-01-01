import assert from 'node:assert/strict';
import { once } from 'node:events';
import { readFile } from 'node:fs/promises';
import { createServer } from 'node:http';
import { test } from 'node:test';
import packagedChromium from '@sparticuz/chromium';
import { chromium } from 'playwright-core';
import { getDocument } from 'pdfjs-dist/legacy/build/pdf.mjs';

const expected = new URL('../fixtures/homepage-v1.json', import.meta.url);
const assets = new URL('./dist/editor/browser/', import.meta.url);
const assetPath = /^\/(?:media\/)?[a-zA-Z0-9_-]+(?:\.[a-zA-Z0-9_-]+)+$/;
const contentTypes = {
  html: 'text/html',
  js: 'application/javascript',
  css: 'text/css',
  woff2: 'font/woff2',
  svg: 'image/svg+xml',
};

test('homepage server accepts Angular chunk hashes and restricts asset paths', () => {
  assert.match('/chunk-C-n_TUVu.js', assetPath);
  assert.match('/media/font_A-1.woff2', assetPath);
  assert.doesNotMatch('/media/../index.html', assetPath);
  assert.doesNotMatch('/other/chunk-A.js', assetPath);
});

test('homepage fits the approved paper layout and preserves usable links on phones and in print', async () => {
  const bundle = await readFile(expected);
  const server = createServer(async (request, response) => {
    try {
      const path = request.url === '/' ? '/index.html' : request.url;
      if (!assetPath.test(path)) {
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
        await route.fulfill({ contentType: 'application/json', body: bundle });
      });
      const privateRequests = [];
      page.on('request', (request) => {
        const path = new URL(request.url()).pathname;
        if (path.startsWith('/v1/') && path !== '/v1/public/resume')
          privateRequests.push(request.method());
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
      await papers.first().waitFor({ state: 'attached' });
      assert.equal(await papers.count(), 2);
      assert.ok(await main.locator('.reading').isVisible());
      assert.equal(await page.getByRole('button', { name: /Reading view|Page view/ }).count(), 0);
      await checkColumns();

      assert.deepEqual(privateRequests, []);
      const workspace = page.getByRole('link', { name: 'My resumes' });
      assert.equal(await workspace.getAttribute('href'), '/admin/editor');
      const print = page.getByRole('button', { name: 'Print resume' });
      await page.keyboard.press('Tab');
      assert.ok(await print.evaluate((element) => element === document.activeElement));
      await page.evaluate(() => {
        window.print = () => document.body.setAttribute('data-print-requested', '');
      });
      await page.keyboard.press('Enter');
      await page.locator('body[data-print-requested]').waitFor();
      await page.keyboard.press('Tab');
      assert.ok(await workspace.evaluate((element) => element === document.activeElement));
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
        await main
          .locator('.paper :is(button, input, textarea, select, [contenteditable])')
          .count(),
        0,
      );

      await page.setViewportSize({ width: 320, height: 800 });
      assert.ok((await skills.boundingBox()).y > (await experience.boundingBox()).y);
      assert.ok(await print.isVisible());
      assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));

      await page.reload();
      await main.locator('.reading').waitFor();
      await papers.first().waitFor({ state: 'attached' });
      assert.equal(await name.count(), 1);
      assert.equal(await links.count(), labels.length);
      assert.ok(await main.locator('.reading').isVisible());
      assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
      const pdf = await page.pdf({ preferCSSPageSize: true });
      const load = getDocument({ data: Uint8Array.from(pdf), verbosity: 0 });
      try {
        const document = await load.promise;
        assert.equal(document.numPages, 2);
        for (const [number, heading] of [
          [1, 'Experience'],
          [2, 'Education'],
        ]) {
          const sheet = await document.getPage(number);
          const text = (await sheet.getTextContent()).items.map((item) => item.str).join(' ');
          assert.ok(text.includes(heading));
          assert.doesNotMatch(text, /My resumes|Print resume|Reading view/);
        }
      } finally {
        await load.destroy();
      }
      assert.ok(await print.isVisible());
      assert.deepEqual(privateRequests, []);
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
