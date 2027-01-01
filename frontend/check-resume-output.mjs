import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtemp, mkdir, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { randomUUID } from 'node:crypto';
import { after, before, test } from 'node:test';
import { setTimeout as delay } from 'node:timers/promises';
import environment from '../fixtures/evidence-v1.json' with { type: 'json' };
import { approvedBundle, baseCases, boundaryCases } from './output-corpus.mjs';
import { browserVersion, inspectPdf, launchFixtureBrowser } from './check-output.mjs';

const origin = 'https://output-assurance.invalid';
const evidence = 'artifacts/output-assurance';
const fontWaitMs = 10000;
const fontPollMs = 100;
const worker = resolve(
  '../backend/src/TailorFolio.RenderWorker/bin/Debug/net11.0/TailorFolio.RenderWorker.dll',
);
const draft = {
  id: '08360b71-32f6-4eb1-9f85-a95813a46fbb',
  version: 1,
  title: 'Output assurance',
  created: '2026-12-26T00:00:00Z',
};
const collection = '/v1/workspaces/w/resumes';
const resource = collection + '/' + draft.id;
const reviewPath = resource + '/revisions/review';
const reference = 'a'.repeat(64);
const sharePath = '/r/' + reference;
const api = new Map([
  ['/v1/auth/session', { userId: 'owner', roles: ['User'] }],
  ['/v1/auth/csrf', { token: 'fixture' }],
  ['/v1/workspaces/current', { id: 'w' }],
  ['/v1/workspaces/w/profile', { ownerId: 'owner', entries: [], next: null }],
  ['/v1/workspaces/w/print-defaults', { paper: 'a4', orientation: 'portrait', version: 1 }],
  [
    '/v1/workspaces/w/design-studio/library',
    { templates: [], themes: [], records: [], fonts: [], components: [] },
  ],
  [collection, { drafts: [draft], next: null }],
  [resource, { draft, fields: [], preferences: { pinned: [], preferred: [], excluded: [] } }],
  [
    '/v1/workspaces/w/design-studio/drafts/' + draft.id,
    {
      reference: { draft: draft.id, draftVersion: draft.version, version: 1 },
      design: { schema: 1, root: 'root', nodes: [], unplaced: [] },
      items: [],
    },
  ],
  [resource + '/revisions', []],
]);
const results = [];
const faults = [];
let browser;
let editor;
let recipient;
let stage;
let bundle = approvedBundle(boundaryCases[0]);

async function mount(page) {
  page.setDefaultTimeout(18000);
  page.on('pageerror', (error) => faults.push(error.message));
  await page.route('**/*', (route) => {
    const request = route.request();
    const { origin: requestOrigin, pathname } = new URL(request.url());
    if (requestOrigin !== origin) {
      faults.push('Unexpected external request');
      return route.abort();
    }
    if (pathname === '/v1/access/editor') return route.fulfill({ status: 204 });
    if (pathname === reviewPath) {
      assert.equal(request.postDataJSON().paper, bundle.document.page.Paper.size);
      return route.fulfill({
        json: {
          reference: { draft: draft.id, draftVersion: draft.version, version: 1 },
          recipient: bundle,
          approval: 'A'.repeat(64),
          error: null,
          diagnostics: [],
        },
      });
    }
    if (pathname === '/v1/public/shares/' + reference) return route.fulfill({ json: bundle });
    if (api.has(pathname)) return route.fulfill({ json: api.get(pathname) });

    const path = request.isNavigationRequest() ? 'index.html' : pathname.slice(1);
    if (!/^(?:media\/)?[\w.-]+$/.test(path) || path.includes('..')) return route.abort();
    return route.fulfill({
      path: join('dist', 'editor', 'browser', path),
    });
  });
}

before(async () => {
  stage = await mkdtemp(join(tmpdir(), 'output-assurance-'));
  await mkdir(evidence, { recursive: true });
  browser = await launchFixtureBrowser('output-assurance');
  const context = await browser.newContext({
    viewport: { width: 1440, height: 1000 },
    locale: environment.locale,
    timezoneId: environment.timeZone,
    serviceWorkers: 'block',
    reducedMotion: 'reduce',
    offline: true,
  });
  editor = await context.newPage();
  recipient = await context.newPage();
  await mount(editor);
  await mount(recipient);
  await editor.goto(origin + '/admin/editor/');
  await editor.getByRole('button', { name: new RegExp(draft.title) }).click();
  await editor.getByRole('button', { name: 'Review and sharing' }).click();
  await editor.getByRole('button', { name: 'Refresh preview' }).waitFor();
});

after(async () => {
  try {
    await browser?.close();
    await writeFile(
      join(evidence, 'results.json'),
      JSON.stringify(
        {
          browser: browserVersion,
          fixture: 'output-assurance-v1',
          locale: environment.locale,
          timeZone: environment.timeZone,
          results,
        },
        null,
        2,
      ) + '\n',
    );
  } finally {
    if (stage) await rm(stage, { recursive: true, force: true });
  }
});

function normalized(text) {
  return text.normalize('NFC').replace(/\s/gu, '');
}

function visibleText(node) {
  return [node.text ?? '', ...node.children.map(visibleText)].join('');
}

function accessibleOrder(node) {
  const labels = ['Heading', 'Link'].includes(node.role)
    ? [
        node.role.toLowerCase() +
          ' "' +
          node.text +
          '"' +
          (node.role === 'Heading' ? ' [level=' + node.level + ']' : ''),
      ]
    : [];
  return [...labels, ...node.children.flatMap(accessibleOrder)];
}

async function readingOrder(region) {
  return (await region.ariaSnapshot())
    .split('\n')
    .map((line) => line.trim())
    .filter((line) => /^- (heading|link) /.test(line))
    .map((line) => line.slice(2).replace(/:$/, ''));
}

async function visibleStyles(region, compareRows) {
  const timeline = region.locator('[data-block="Timeline"]');
  const tag = region.locator('[data-block="Tag"]');
  assert.equal(await timeline.count(), 1);
  assert.equal(await tag.count(), 1);
  const marker = await timeline
    .locator('[data-block="SpacedRow"]')
    .evaluate((node) => getComputedStyle(node).backgroundImage);
  assert.match(marker, /^radial-gradient/);
  const tagStyle = await tag.evaluate((node) => {
    const style = getComputedStyle(node);
    const label = node.querySelector('p').getBoundingClientRect();
    return {
      radius: Number.parseFloat(style.borderRadius),
      height: node.getBoundingClientRect().height,
      labelHeight: label.height,
      lineHeight: Number.parseFloat(style.lineHeight),
    };
  });
  assert.ok(tagStyle.radius > 0);
  assert.ok(
    tagStyle.labelHeight <= tagStyle.lineHeight * 2 && tagStyle.height <= tagStyle.labelHeight + 10,
    'The Skills tag stays close to its label height',
  );

  if (compareRows) {
    const [standard, compact] = await Promise.all(
      ['Standard', 'Compact'].map((variant) =>
        region.locator('[data-print-fragment="' + variant + '-identity"]').evaluate((node) => {
          const [title, employer] = [...node.children].map((child) =>
            child.getBoundingClientRect(),
          );
          return { delta: employer.top - title.top, titleHeight: title.height };
        }),
      ),
    );
    assert.ok(
      standard.delta >= standard.titleHeight - 1,
      'Standard places the employer below the title',
    );
    assert.ok(
      Math.abs(compact.delta) < compact.titleHeight / 2,
      'Compact puts the employer on the title row',
    );
  }
}

async function selectedFonts(page, selector, expected = []) {
  const session = await page.context().newCDPSession(page);
  try {
    await session.send('DOM.enable');
    await session.send('CSS.enable');
    const { root } = await session.send('DOM.getDocument');
    const { nodeId } = await session.send('DOM.querySelector', {
      nodeId: root.nodeId,
      selector,
    });
    // The view may render before Angular applies its deferred stylesheet. Even a
    // resolved fonts.ready promise can precede the browser's switch to the bundled faces.
    const deadline = performance.now() + fontWaitMs;
    while (true) {
      const { fonts } = await session.send('CSS.getPlatformFontsForNode', { nodeId });
      const selected = fonts.map(({ familyName, isCustomFont }) => ({ familyName, isCustomFont }));
      if (
        expected.every((family) => usesBundledFont(selected, family)) ||
        performance.now() >= deadline
      )
        return selected;

      await delay(fontPollMs);
    }
  } finally {
    await session.detach();
  }
}

function usesBundledFont(fonts, family) {
  return fonts.some(({ familyName, isCustomFont }) => isCustomFont && familyName === family);
}

async function renderPdf() {
  const job = randomUUID();
  const result = spawnSync(
    'dotnet',
    [
      worker,
      job,
      stage,
      process.execPath,
      resolve('render-pdf.mjs'),
      resolve('dist/print-worker/browser'),
    ],
    { input: JSON.stringify(bundle), encoding: 'utf8', timeout: 70000 },
  );
  assert.ifError(result.error);
  assert.equal(result.status, 0, result.stderr);
  const path = join(stage, job.replaceAll('-', ''), 'resume.pdf');
  return { path, bytes: await readFile(path) };
}

for (const item of [...boundaryCases, ...baseCases]) {
  const id = [item.layout, 'a4', item.script, item.boundary].filter(Boolean).join('-');
  test(id, async () => {
    bundle = approvedBundle(item);
    const root = bundle.document.root;
    const expected = normalized(visibleText(root));
    const href = bundle.document.destinations[0].destination;
    const review = editor.locator('app-review-sharing');
    const paper = review.getByLabel('Paper size');
    const paperValue = String(bundle.document.page.Paper.size);
    const surfaces = review.locator('.print-pages:not(.planning) [data-print-surface]');
    await surfaces.first().waitFor();
    const previousPage = await surfaces.first().elementHandle();
    const response = editor.waitForResponse((item) => new URL(item.url()).pathname === reviewPath);
    if ((await paper.inputValue()) === paperValue)
      await review.getByRole('button', { name: 'Refresh preview' }).click();
    else await paper.selectOption(paperValue);
    const reviewResponse = await response;
    assert.ok(reviewResponse.ok());
    // The response can arrive while the previous preview is still visible, even for identical text.
    await editor.waitForFunction((page) => !page.isConnected, previousPage);
    await previousPage.dispose();
    await surfaces.first().waitFor();
    assert.equal(await review.locator('[data-print-issue]').count(), 0);
    const editorPages = (await surfaces.allTextContents()).map(normalized);
    assert.equal(editorPages.join(''), expected, 'Editor reading order');
    const expectedAccess = accessibleOrder(root);
    const editorAccess = (await Promise.all((await surfaces.all()).map(readingOrder))).flat();
    assert.deepEqual(editorAccess, expectedAccess, 'Editor accessible reading order');
    const compareRows = item.layout === 'single-column' && item.script === 'latin';
    await visibleStyles(review.locator('.print-pages'), compareRows);

    assert.deepEqual(
      await surfaces.locator('a').evaluateAll((links) => links.map((link) => link.href)),
      [href],
    );
    const editorWidth = Number.parseFloat(
      await surfaces.first().evaluate((node) => node.style.width),
    );
    assert.equal(editorWidth, 210);

    await recipient.setViewportSize({ width: 360, height: 850 });
    await recipient.goto(origin + sharePath);
    const document = recipient.locator('tf-document-preview');
    await document.getByRole('heading', { level: 1 }).waitFor();
    const heading = '[role=heading][aria-level="1"]';
    const recipientHeading = 'tf-document-preview ' + heading;
    const expectedFonts = [
      ...(item.script === 'devanagari' || item.script === 'mixed' ? ['Noto Sans Devanagari'] : []),
      ...(item.script === 'telugu' || item.script === 'mixed' ? ['Noto Sans Telugu'] : []),
    ];
    const fonts = await selectedFonts(recipient, recipientHeading, expectedFonts);
    if (!expectedFonts.every((family) => usesBundledFont(fonts, family))) {
      const fontState = await recipient.locator(recipientHeading).evaluate((node) => ({
        stack: getComputedStyle(node).fontFamily,
        sheets: [...node.ownerDocument.styleSheets].map((sheet) => sheet.media.mediaText),
        faces: [...node.ownerDocument.fonts].map(({ family, status }) => ({ family, status })),
      }));
      assert.fail('Recipient fonts ' + JSON.stringify({ selected: fonts, ...fontState }));
    }
    assert.equal(normalized(await document.innerText()), expected, 'Recipient reading order');
    assert.deepEqual(
      await readingOrder(document),
      expectedAccess,
      'Recipient accessible reading order',
    );
    await visibleStyles(document, false);
    assert.equal(await document.getByRole('link').getAttribute('href'), href);
    assert.equal(
      await document.evaluate(
        (node) => node.scrollWidth <= Math.ceil(node.getBoundingClientRect().width),
      ),
      true,
    );
    const editorFonts = await selectedFonts(editor, '[data-print-surface] ' + heading);
    for (const family of expectedFonts) {
      const expectedPaperFonts =
        family === 'Noto Sans Devanagari' && item.boundary !== 'serif-fallback'
          ? [family, 'Noto Sans']
          : [family];
      assert.ok(
        expectedPaperFonts.some((family) => usesBundledFont(editorFonts, family)),
        'Editor fonts ' + JSON.stringify(editorFonts),
      );
    }
    if (item.boundary === 'serif-fallback') assert.ok(usesBundledFont(editorFonts, 'Noto Serif'));

    const { path, bytes } = await renderPdf();
    const pdfPages = inspectPdf(bytes, 'pdftotext', ['-raw', '-enc', 'UTF-8', '-', '-']).split(
      '\f',
    );
    assert.equal(pdfPages.pop(), '');
    assert.deepEqual(pdfPages.map(normalized), editorPages, 'PDF extraction and page boundaries');
    // Chromium's Type 3 subsets can share a name across different script faces.
    const pdfFonts = inspectPdf(bytes, 'pdffonts', ['-']).trimEnd().split('\n').slice(2);
    assert.ok(
      pdfFonts.length > 0 &&
        pdfFonts.every((row) => /\s+yes\s+yes\s+yes\s+\d+\s+\d+\s*$/.test(row)),
      'PDF fonts have embedded subsets and Unicode maps',
    );
    if (item.boundary === 'oversized-paragraph') assert.ok(pdfPages.length > 1);

    const annotations = inspectPdf(bytes, 'pdfinfo', ['-url', '-']);
    const urls = [...annotations.matchAll(/^\s*\d+\s+Annotation\s+(\S+)\s*$/gm)].map(
      (match) => match[1],
    );
    assert.ok(urls.length > 0 && urls.every((url) => url === href), 'PDF link annotations');
    if (item.boundary === 'long-link') assert.ok(urls.length > 1);
    assert.deepEqual(faults.splice(0), []);

    if (item.script === 'mixed' && !item.boundary) {
      await recipient.setViewportSize({ width: 960, height: 900 });
      // Capture the paper without the workspace toolbar covering the top as Chromium scrolls.
      const chrome = await editor.addStyleTag({
        content: 'app-fork-editor .toolbar { visibility: hidden }',
      });
      try {
        await surfaces.first().screenshot({ path: join(evidence, id + '-editor.png') });
      } finally {
        await chrome.evaluate((node) => node.remove());
      }
      await document.screenshot({ path: join(evidence, id + '-recipient.png') });
      const capture = spawnSync('pdftoppm', [
        '-png',
        '-r',
        '90',
        '-f',
        '1',
        '-l',
        '1',
        '-singlefile',
        path,
        join(evidence, id + '-pdf'),
      ]);
      assert.ifError(capture.error);
      assert.equal(capture.status, 0, capture.stderr?.toString());
    }
    results.push({
      id,
      pages: pdfPages.length,
      annotations: urls.length,
      recipientHeadingFonts: fonts,
      editorHeadingFonts: editorFonts,
      embeddedPdfSubsets: pdfFonts.length,
      accessibleHeadingsAndLinks: expectedAccess.length,
    });
  });
}
