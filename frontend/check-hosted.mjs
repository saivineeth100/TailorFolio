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
  const measurement = shares + '/measurement';
  const viewerMeasurement = shares + '/pdf/measurement';
  const observed = [];
  // Match the API session lifetime. A distant expiry can overflow Chromium's timer
  // and cancel page measurement before the one-second visibility check.
  const sessionLifetimeMs = 30 * 60 * 1_000;
  const expiresAt = new Date(Date.now() + sessionLifetimeMs).toISOString();
  let active = true;
  let allowDownload = false;
  let allowLinkMeasurement = false;
  const linkSignals = [];
  let fileRequests = 0;
  let downloadRequests = 0;
  let downloadIntent;
  let server;
  try {
    await page.setContent(
      '<h1>First PDF page</h1><h1 style="break-before:page">Second PDF page</h1>',
    );
    const pdf = await page.pdf();
    server = createServer(async (request, response) => {
      const path = new URL(request.url, 'http://localhost').pathname;
      if (path === '/approved-destination') {
        response.writeHead(200, { 'Content-Type': 'text/plain' }).end('Approved destination');
        return;
      }
      if (path === measurement + '/link-request') {
        const chunks = [];
        for await (const chunk of request) chunks.push(chunk);
        linkSignals.push({
          method: request.method,
          body: JSON.parse(Buffer.concat(chunks).toString()),
          cookie: request.headers.cookie,
          referer: request.headers.referer,
        });
        response.writeHead(503).end(() => server.emit('link-signal'));
        return;
      }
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
                {
                  role: 'Link',
                  handle: 'web-link',
                  style: {},
                  text: 'Open approved link',
                  link: 'approved-slot',
                  children: [],
                },
              ],
            },
            page: {},
            destinations: [
              {
                handle: 'approved-slot',
                destination: 'http://' + request.headers.host + '/approved-destination',
              },
            ],
          },
        };
        response
          .writeHead(200, { 'Content-Type': 'application/json' })
          .end(JSON.stringify(path === shares ? bundle : { allowDownload }));
        return;
      }
      if (
        path === viewerMeasurement ||
        path === viewerMeasurement + '/viewer-request' ||
        path === viewerMeasurement + '/page-visible' ||
        path === measurement ||
        path === measurement + '/page-request' ||
        path === measurement + '/page-visible' ||
        path === measurement + '/pixel'
      ) {
        if (!active) {
          response.writeHead(404).end();
          return;
        }
        const chunks = [];
        for await (const chunk of request) chunks.push(chunk);
        const raw = Buffer.concat(chunks).toString();
        observed.push({
          method: request.method,
          path,
          body: raw ? JSON.parse(raw) : null,
          cookie: request.headers.cookie,
          referer: request.headers.referer,
          pixel: request.headers['x-tailorfolio-pixel'],
        });
        if (path === measurement + '/pixel') {
          response
            .writeHead(200, { 'Content-Type': 'image/gif' })
            .end(Buffer.from('R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7', 'base64'));
        } else if (path === viewerMeasurement && request.method === 'GET') {
          response.writeHead(200, { 'Content-Type': 'application/json' }).end(
            JSON.stringify({
              notice: 'Allow viewer measurement.',
              challenge: 'viewer-offer',
              expiresAt,
            }),
          );
        } else if (path === viewerMeasurement) {
          response.writeHead(200, { 'Content-Type': 'application/json' }).end(
            JSON.stringify({
              proof: 'viewer-consent',
              expiresAt,
              pageVisibilityAllowed: true,
              downloadAllowed: allowDownload,
            }),
          );
        } else if (request.method === 'GET') {
          response.writeHead(200, { 'Content-Type': 'application/json' }).end(
            JSON.stringify({
              notice: 'Allow optional measurement.',
              challenge: 'offer',
              expiresAt,
              sessionScope: 'acef23ae-7f8e-4588-9c40-93b40ff1aaab',
            }),
          );
        } else if (path === measurement) {
          response.writeHead(200, { 'Content-Type': 'application/json' }).end(
            JSON.stringify({
              proof: 'consent',
              expiresAt,
              linkAllowed: allowLinkMeasurement,
              webActivityAllowed: !allowLinkMeasurement,
            }),
          );
        } else if (path === measurement + '/page-request') {
          response
            .writeHead(204, {
              'X-TailorFolio-Session': 'opaque-session-handle',
              'X-TailorFolio-Session-Expires': expiresAt,
              'X-TailorFolio-Pixel': 'pixel-ticket',
            })
            .end();
        } else {
          response.writeHead(204).end();
        }
        return;
      }
      if (path === viewer + '/file' || path === viewer + '/download') {
        const download = path.endsWith('/download');
        if (download) {
          downloadRequests++;
          assert.equal(request.method, 'POST');
          const chunks = [];
          for await (const chunk of request) chunks.push(chunk);
          downloadIntent = new URLSearchParams(Buffer.concat(chunks).toString());
        } else {
          fileRequests++;
        }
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
        const content = await readFile(new URL('./dist/editor/browser' + asset, import.meta.url));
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

    await page.context().addCookies([{ name: 'session', value: 'synthetic', url: origin }]);
    await page.goto(origin + web);
    await page.getByText('Approved web resume').waitFor();
    const decline = page.getByRole('button', { name: 'Continue without measurement' });
    await decline.press('Enter');
    await page.getByText('Activity measurement is off for this visit.').waitFor();
    assert.deepEqual(
      observed.map(({ method }) => method),
      ['GET'],
    );

    await page.reload();
    const accept = page.getByRole('button', { name: 'Allow measurement' });
    const visible = page.waitForResponse(
      (response) =>
        response.url() === origin + measurement + '/page-visible' && response.status() === 204,
    );
    await accept.press('Enter');
    await page.getByText('Activity measurement allowed for this visit.').waitFor();
    await visible;
    await page.getByText('Approved web resume').waitFor();
    assert.deepEqual(
      observed.map(({ method, path, body }) => ({ method, path, body })),
      [
        { method: 'GET', path: measurement, body: null },
        { method: 'GET', path: measurement, body: null },
        { method: 'POST', path: measurement, body: { challenge: 'offer', accepted: true } },
        { method: 'POST', path: measurement + '/page-request', body: { proof: 'consent' } },
        { method: 'GET', path: measurement + '/pixel', body: null },
        { method: 'POST', path: measurement + '/page-visible', body: { proof: 'consent' } },
      ],
    );
    assert.equal(
      observed.find(({ path }) => path === measurement + '/pixel').pixel,
      'pixel-ticket',
    );
    let blockedPixels = 0;
    await page.route(origin + measurement + '/pixel', (route) => {
      blockedPixels++;
      return route.abort();
    });
    await page.reload();
    const reloadedVisible = page.waitForResponse(
      (response) =>
        response.url() === origin + measurement + '/page-visible' && response.status() === 204,
    );
    await accept.waitFor();
    assert.deepEqual(
      observed.slice(6).map(({ method }) => method),
      ['GET'],
    );
    await accept.press('Enter');
    await reloadedVisible;
    assert.equal(blockedPixels, 1);
    assert.deepEqual(observed[7].body, {
      challenge: 'offer',
      accepted: true,
      session: 'opaque-session-handle',
    });

    await page.reload();
    await decline.press('Enter');
    await page.getByText('Activity measurement is off for this visit.').waitFor();
    assert.equal(await page.evaluate(() => sessionStorage.length), 0);
    assert.ok(observed.every(({ cookie, referer }) => !cookie && !referer));

    await page.goto(origin + viewer);
    await page.getByText('Page 1 of 2', { exact: true }).waitFor();
    assert.match(
      await page.getByRole('region', { name: 'Page 1 text' }).textContent(),
      /First PDF page/,
    );
    assert.equal(await page.getByRole('link', { name: 'Download PDF' }).count(), 0);
    assert.equal(await page.getByRole('button', { name: 'Download PDF' }).count(), 0);
    assert.ok(fileRequests > 0);
    assert.equal(downloadRequests, 0);
    await accept.waitFor();
    const choice = await page.locator('app-measurement-choice').boundingBox();
    const paper = await page.locator('canvas').boundingBox();
    assert.ok(paper.y >= choice.y + choice.height, 'Consent must sit above the PDF');
    assert.deepEqual(
      observed.slice(11).map(({ method, path }) => ({ method, path })),
      [{ method: 'GET', path: viewerMeasurement }],
    );
    allowDownload = true;
    await accept.press('Enter');
    await page.getByText('Viewer and download measurement allowed for this visit.').waitFor();
    assert.deepEqual(
      observed.slice(12, 14).map(({ path, body }) => ({ path, body })),
      [
        { path: viewerMeasurement, body: { challenge: 'viewer-offer', accepted: true } },
        { path: viewerMeasurement + '/viewer-request', body: { proof: 'viewer-consent' } },
      ],
    );

    async function checkVisiblePage(pageNumber) {
      if (
        observed.some(
          ({ path, body }) =>
            path === viewerMeasurement + '/page-visible' &&
            body?.proof === 'viewer-consent' &&
            body?.page === pageNumber,
        )
      )
        return;

      const reported = page.waitForResponse(
        (response) =>
          response.url() === origin + viewerMeasurement + '/page-visible' &&
          response.request().postDataJSON().page === pageNumber &&
          response.status() === 204,
      );
      await page.locator('canvas').scrollIntoViewIfNeeded();
      await reported;
      assert.deepEqual(observed.at(-1).body, { proof: 'viewer-consent', page: pageNumber });
    }
    await checkVisiblePage(1);

    await page.getByRole('spinbutton', { name: 'Page' }).fill('2');
    await page.getByRole('spinbutton', { name: 'Page' }).press('Enter');
    await page.getByText('Page 2 of 2', { exact: true }).waitFor();
    assert.match(
      await page.getByRole('region', { name: 'Page 2 text' }).textContent(),
      /Second PDF page/,
    );
    assert.equal(downloadRequests, 0);
    await page.getByText('Viewer and download measurement allowed for this visit.').waitFor();
    await checkVisiblePage(2);
    assert.equal(observed.length, 16);
    const [download] = await Promise.all([
      page.waitForEvent('download'),
      page.getByRole('button', { name: 'Download PDF' }).click(),
    ]);
    assert.equal(download.suggestedFilename(), 'resume.pdf');
    assert.equal(downloadRequests, 1);
    assert.equal(downloadIntent.get('proof'), 'viewer-consent');
    assert.match(downloadIntent.get('intent'), /^[a-f0-9-]{36}$/);

    active = false;
    await page.getByRole('button', { name: 'Previous page' }).click();
    await page.getByText('This PDF share is unavailable.').waitFor();
    assert.equal(await page.getByRole('region', { name: 'Page 2 text' }).count(), 0);
    assert.equal(await page.locator('canvas').isVisible(), false);
    assert.equal(await page.getByRole('link', { name: 'Download PDF' }).count(), 0);
    assert.equal(await page.getByRole('button', { name: 'Download PDF' }).count(), 0);
    assert.equal(downloadRequests, 1);
    await page.goto(origin + web);
    await page.getByText('This share is unavailable.').waitFor();
    assert.equal(observed.length, 16);

    active = true;
    allowLinkMeasurement = true;
    const approvedLink = page.getByRole('link', { name: 'Open approved link' });
    await page.goto(origin + web);
    await Promise.all([
      page.waitForURL(origin + '/approved-destination'),
      approvedLink.press('Enter'),
    ]);
    assert.equal(linkSignals.length, 0);

    await page.goto(origin + web);
    await accept.press('Enter');
    await page.getByText('Link measurement allowed for this visit.').waitFor();
    const report = once(server, 'link-signal', { signal: AbortSignal.timeout(15_000) });
    await Promise.all([
      report,
      page.waitForURL(origin + '/approved-destination'),
      approvedLink.press('Enter'),
    ]);
    assert.equal(linkSignals.length, 1);
    const [signal] = linkSignals;
    assert.equal(signal.method, 'POST');
    assert.equal(signal.cookie, undefined);
    assert.equal(signal.referer, undefined);
    assert.match(signal.body.intent, /^[a-f0-9-]{36}$/);
    assert.deepEqual(signal.body, {
      proof: 'consent',
      slot: 'approved-slot',
      intent: signal.body.intent,
    });
    assert.equal(observed.at(-1).path, measurement);
  } finally {
    await browser.close();
    if (server) await new Promise((resolve) => server.close(resolve));
  }
});
