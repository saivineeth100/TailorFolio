import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { createServer } from 'node:http';
import { once } from 'node:events';
import { extname } from 'node:path';
import { test } from 'node:test';
import packagedChromium from '@sparticuz/chromium';
import { chromium } from 'playwright-core';

const contentTypes = {
  '.html': 'text/html',
  '.js': 'application/javascript',
  '.mjs': 'application/javascript',
  '.css': 'text/css',
  '.wasm': 'application/wasm',
};

test('hosted recipient pages check access and keep viewing separate from downloading', async () => {
  const browser = await chromium.launch({
    executablePath: await packagedChromium.executablePath(),
  });
  const page = await browser.newPage();
  page.setDefaultTimeout(15_000);
  const reference = 'a'.repeat(64);
  const web = '/r/' + reference;
  const viewer = '/viewer/' + reference;
  const shares = '/v1/public/shares/' + reference;
  let active = true;
  let allowDownload = false;
  let fileRequests = 0;
  let downloadRequests = 0;
  let server;
  try {
    await page.setContent(
      '<h1>First PDF page</h1><h1 style="break-before:page">Second PDF page</h1>',
    );
    const pdf = await page.pdf();
    server = createServer(async (request, response) => {
      const path = new URL(request.url, 'http://localhost').pathname;
      if (path === shares || path === shares + '/pdf') {
        if (!active) {
          response.writeHead(404).end();
          return;
        }
        const bundle = {
          formatVersion: 1,
          document: {
            root: {
              role: 'Document',
              handle: 'document',
              style: {},
              children: [
                {
                  role: 'Text',
                  handle: 'text',
                  style: {},
                  text: 'Approved web resume',
                  children: [],
                },
              ],
            },
            page: {},
            destinations: [],
          },
        };
        response
          .writeHead(200, { 'Content-Type': 'application/json' })
          .end(JSON.stringify(path === shares ? bundle : { allowDownload }));
        return;
      }
      if (path === viewer + '/file' || path === viewer + '/download') {
        const download = path.endsWith('/download');
        if (download) downloadRequests++;
        else fileRequests++;
        if (!active || (download && !allowDownload)) {
          response.writeHead(404).end();
          return;
        }
        const headers = { 'Content-Type': 'application/pdf', 'Accept-Ranges': 'bytes' };
        if (download) headers['Content-Disposition'] = 'attachment; filename="resume.pdf"';
        const range = /^bytes=(\d+)-(\d*)$/.exec(request.headers.range ?? '');
        if (range && !download) {
          const start = Number(range[1]);
          const end = Math.min(range[2] ? Number(range[2]) : pdf.length - 1, pdf.length - 1);
          response
            .writeHead(206, {
              ...headers,
              'Content-Length': end - start + 1,
              'Content-Range': 'bytes ' + start + '-' + end + '/' + pdf.length,
            })
            .end(pdf.subarray(start, end + 1));
          return;
        }
        response.writeHead(200, { ...headers, 'Content-Length': pdf.length }).end(pdf);
        return;
      }
      const asset = path === web || path === viewer ? '/index.html' : path;
      if (!/^\/[a-zA-Z0-9_./-]+$/.test(asset) || asset.includes('..')) {
        response.writeHead(404).end();
        return;
      }
      try {
        const content = await readFile(
          new URL('./dist/recipient/browser' + asset, import.meta.url),
        );
        response
          .writeHead(200, {
            'Content-Type': contentTypes[extname(asset)] ?? 'application/octet-stream',
          })
          .end(content);
      } catch {
        response.writeHead(404).end();
      }
    }).listen(0, '127.0.0.1');
    await once(server, 'listening');
    const origin = 'http://127.0.0.1:' + server.address().port;

    await page.goto(origin + web);
    await page.getByText('Approved web resume').waitFor();
    await page.goto(origin + viewer);
    await page.getByText('Page 1 of 2', { exact: true }).waitFor();
    assert.match(
      await page.getByRole('region', { name: 'Page 1 text' }).textContent(),
      /First PDF page/,
    );
    assert.equal(await page.getByRole('link', { name: 'Download PDF' }).count(), 0);
    assert.ok(fileRequests > 0);
    assert.equal(downloadRequests, 0);

    allowDownload = true;
    await page.getByRole('spinbutton', { name: 'Page' }).fill('2');
    await page.getByRole('spinbutton', { name: 'Page' }).press('Enter');
    await page.getByText('Page 2 of 2', { exact: true }).waitFor();
    assert.match(
      await page.getByRole('region', { name: 'Page 2 text' }).textContent(),
      /Second PDF page/,
    );
    assert.equal(downloadRequests, 0);
    const [download] = await Promise.all([
      page.waitForEvent('download'),
      page.getByRole('link', { name: 'Download PDF' }).click(),
    ]);
    assert.equal(download.suggestedFilename(), 'resume.pdf');
    assert.equal(downloadRequests, 1);

    active = false;
    await page.getByRole('button', { name: 'Previous page' }).click();
    await page.getByText('This PDF share is unavailable.').waitFor();
    assert.equal(await page.getByRole('region', { name: 'Page 2 text' }).count(), 0);
    assert.equal(await page.locator('canvas').isVisible(), false);
    assert.equal(await page.getByRole('link', { name: 'Download PDF' }).count(), 0);
    assert.equal(downloadRequests, 1);
    await page.goto(origin + web);
    await page.getByText('This share is unavailable.').waitFor();
  } finally {
    await browser.close();
    if (server) await new Promise((resolve) => server.close(resolve));
  }
});
