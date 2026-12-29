import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtemp, readFile, readdir, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { randomUUID } from 'node:crypto';
import { test } from 'node:test';
import { getDocument } from 'pdfjs-dist/legacy/build/pdf.mjs';
import { inspectPdf, launchPrintBrowser } from './print-runtime.mjs';

const executable = resolve(
  '../backend/src/TailorFolio.RenderWorker/bin/Debug/net11.0/TailorFolio.RenderWorker.dll',
);
const script = resolve('render-pdf.mjs');
const assets = resolve('dist/print-worker/browser');
const recipient = resolve('dist/recipient/browser');
const link = 'https://example.test/portfolio';
const email = 'mailto:owner@example.test';
const phone = 'tel:+14155550173';

function semantic(handle, role, text, children = [], extra = {}) {
  return { handle, role, children, text, style: {}, ...extra };
}

function employment(id, identityPresentation, articlePresentation) {
  const style = { ItemGap: { $type: 'length', value: 4, unit: 1 } };
  const identity = semantic(
    id + '-identity',
    'Group',
    null,
    [
      semantic(id + '-title', 'Heading', id + 'Title', [], { level: 3 }),
      semantic(id + '-employer', 'Text', id + 'Employer'),
    ],
    { style, presentation: identityPresentation },
  );
  return semantic(
    id,
    'Article',
    null,
    [
      semantic(id + '-header', 'Group', null, [identity], {
        presentation: 'SpacedRow',
        keepWithNext: true,
      }),
      semantic(id + '-achievement', 'List', null, [
        semantic(id + '-bullet', 'ListItem', id + 'Achievement'),
      ]),
    ],
    { presentation: articlePresentation },
  );
}

function wordTop(boxes, word) {
  const token = [...boxes.matchAll(/<word [^>]*yMin="([^"]+)"[^>]*>([^<]+)<\/word>/g)].find(
    ([, , text]) => text === word,
  );
  assert.ok(token, 'Missing word in PDF: ' + word);
  return Number(token[1]);
}

function bundle(size) {
  const content = [
    semantic('name', 'Heading', 'Sample resume', [], { level: 1 }),
    semantic(
      'languages',
      'Text',
      'Dev: \u0928\u092e\u0938\u094d\u0924\u0947 Telugu: \u0c28\u0c2e\u0c38\u0c4d\u0c24\u0c47',
    ),
    semantic('project', 'Link', 'Project site', [], { link: 'project-href' }),
    semantic('email', 'Link', 'Email contact', [], { link: 'email-href' }),
    semantic('phone', 'Link', 'Phone contact', [], { link: 'phone-href' }),
    semantic('literal', 'Text', '<img src="https://example.test/blocked">'),
    semantic('list', 'List', null, [
      semantic('first', 'ListItem', 'First named result'),
      semantic('second', 'ListItem', 'Second named result'),
    ]),
    employment('Standard', 'Stack', 'Record'),
    employment('Compact', 'WrappingRow', 'Record'),
    employment('Timeline', 'Stack', 'Timeline'),
    semantic('skill', 'Article', null, [semantic('tag', 'Text', 'Service design')], {
      presentation: 'Tag',
    }),
    ...Array.from({ length: 52 }, (_, index) =>
      semantic('line-' + index, 'Text', 'Entry ' + index + ' verified'),
    ),
  ];
  return {
    formatVersion: 1,
    document: {
      root: semantic('document', 'Document', null, [semantic('page', 'Page', null, content)]),
      page: { Paper: { $type: 'paper', size } },
      destinations: [
        { handle: 'project-href', destination: link },
        { handle: 'email-href', destination: email },
        { handle: 'phone-href', destination: phone },
      ],
    },
  };
}

function run(folder, job, input) {
  return spawnSync('dotnet', [executable, job, folder, process.execPath, script, assets], {
    input: JSON.stringify(input),
    encoding: 'utf8',
    timeout: 70000,
  });
}

test('stages immutable A4 and Letter PDFs with ordered multilingual text and native links', async () => {
  const folder = await mkdtemp(join(tmpdir(), 'pdf-stage-fixture-'));
  try {
    for (const size of [0, 1]) {
      const job = randomUUID();
      const input = bundle(size);
      const first = run(folder, job, input);
      assert.ifError(first.error);
      assert.equal(first.status, 0, first.stderr);
      const artifact = join(folder, job.replaceAll('-', ''));
      const pdf = await readFile(join(artifact, 'resume.pdf'));
      const manifest = JSON.parse(await readFile(join(artifact, 'manifest.json'), 'utf8'));
      const report = inspectPdf(pdf, 'pdfinfo', ['-']);
      assert.match(report, size === 0 ? /Page size:.*\(A4\)/ : /Page size:.*\(letter\)/i);
      const pageCount = Number(/^Pages:\s+(\d+)/m.exec(report)[1]);
      assert.ok(pageCount > 1);
      assert.equal(manifest.PageCount, pageCount);
      assert.equal(manifest.Length, pdf.length);
      const text = inspectPdf(pdf, 'pdftotext', ['-raw', '-enc', 'UTF-8', '-', '-']);
      assert.match(
        text,
        /Sample resume[\s\S]+Project site[\s\S]+First named result[\s\S]+Second named result/,
      );
      assert.ok(text.includes(input.document.root.children[0].children[1].text));
      assert.deepEqual(
        [...text.matchAll(/Entry (\d+) verified/g)].map((entry) => Number(entry[1])),
        Array.from({ length: 52 }, (_, index) => index),
      );
      const boxes = inspectPdf(pdf, 'pdftotext', ['-bbox', '-', '-']);
      assert.ok(wordTop(boxes, 'StandardTitle') < wordTop(boxes, 'StandardEmployer'));
      assert.ok(Math.abs(wordTop(boxes, 'CompactTitle') - wordTop(boxes, 'CompactEmployer')) < 1);
      assert.match(text, /TimelineTitle[\s\S]+TimelineEmployer[\s\S]+TimelineAchievement/);
      assert.equal(text.match(/Service design/g)?.length, 1);
      const annotations = inspectPdf(pdf, 'pdfinfo', ['-url', '-']);
      assert.ok(annotations.includes(link));
      assert.ok(annotations.includes(email));
      assert.ok(annotations.includes(phone));
      assert.ok(text.includes('<img src="https://example.test/blocked">'));
      assert.ok(!annotations.includes('https://example.test/blocked'));
      assert.equal(run(folder, job, input).stdout, first.stdout);
      assert.deepEqual(await readFile(join(artifact, 'resume.pdf')), pdf);
      assert.equal(run(folder, job, bundle(1 - size)).status, 1);
    }
  } finally {
    await rm(folder, { recursive: true, force: true });
  }
});

function deliveryBundle(primary, repeated) {
  const input = bundle(0);
  const content = input.document.root.children[0].children;
  content.splice(
    2,
    1,
    semantic(
      'project',
      'Link',
      'Browse the annotated build and detailed release notes '.repeat(5).trim(),
      [],
      {
        link: 'project-href',
      },
    ),
    semantic('repeat', 'Link', 'Portfolio from the second placement', [], { link: 'repeat-href' }),
    semantic('disabled', 'Link', 'Unavailable reference label', [], { link: 'disabled-href' }),
  );
  input.document.destinations[0].destination = primary;
  input.document.destinations.push({ handle: 'repeat-href', destination: repeated });
  return input;
}

async function linkRects(pdf) {
  const task = getDocument({ data: Uint8Array.from(pdf), verbosity: 0 });
  try {
    const doc = await task.promise;
    const links = [];
    for (let number = 1; number <= doc.numPages; number++) {
      const page = await doc.getPage(number);
      for (const { subtype, url, rect } of await page.getAnnotations()) {
        if (subtype === 'Link') links.push({ number, url, rect });
      }
    }
    return links;
  } finally {
    await task.destroy();
  }
}

test('preserves wrapped and repeated link slots across web, clean PDF and separate redirect copies', async () => {
  const folder = await mkdtemp(join(tmpdir(), 'pdf-link-parity-'));
  const ref = 'a'.repeat(64);
  const sharePath = '/r/' + ref;
  const bundlePath = '/v1/public/shares/' + ref;
  const origin = 'https://recipient.example.test';
  const firstCopy = {
    primary: origin + '/l/' + 'b'.repeat(64),
    repeated: origin + '/l/' + 'c'.repeat(64),
  };
  const secondCopy = {
    primary: origin + '/l/' + 'd'.repeat(64),
    repeated: origin + '/l/' + 'e'.repeat(64),
  };
  let browser;
  try {
    browser = await launchPrintBrowser();
    const page = await browser.newPage({ offline: true, serviceWorkers: 'block' });
    const fileRequests = [];
    let input;
    await page.route('**/*', async (route) => {
      const url = new URL(route.request().url());
      if (url.origin !== origin) {
        fileRequests.push(url.pathname);
        return route.abort();
      }
      if (url.pathname === bundlePath) return route.fulfill({ json: input });
      if (url.pathname === bundlePath + '/measurement' && route.request().method() === 'GET') {
        return route.fulfill({ status: 404 });
      }
      const path = url.pathname === sharePath ? 'index.html' : url.pathname.slice(1);
      if (!/^(?:media\/)?[a-zA-Z0-9_.-]+$/.test(path) || path.includes('..')) {
        fileRequests.push(url.pathname);
        return route.abort();
      }
      return route.fulfill({ path: join(recipient, path) });
    });
    let clean;
    let copyRects;
    for (const [index, { primary, repeated }] of [
      { primary: link, repeated: link },
      firstCopy,
      secondCopy,
    ].entries()) {
      input = deliveryBundle(primary, repeated);
      const label = input.document.root.children[0].children[2].text;
      await page.goto(origin + sharePath);
      const web = page.getByRole('link', { name: label, exact: true });
      assert.equal(await web.getAttribute('href'), primary);
      assert.equal(
        await page
          .getByRole('link', { name: 'Portfolio from the second placement' })
          .getAttribute('href'),
        repeated,
      );
      assert.equal(
        await page.getByRole('link', { name: 'Email contact' }).getAttribute('href'),
        email,
      );
      assert.equal(
        await page.getByRole('link', { name: 'Phone contact' }).getAttribute('href'),
        phone,
      );
      assert.equal(
        await page.getByRole('link', { name: 'Unavailable reference label' }).count(),
        0,
      );
      await page.getByText('Unavailable reference label', { exact: true }).waitFor();

      const job = randomUUID();
      const result = run(folder, job, input);
      assert.ifError(result.error);
      assert.equal(result.status, 0, result.stderr);
      const pdf = await readFile(join(folder, job.replaceAll('-', ''), 'resume.pdf'));
      const text = inspectPdf(pdf, 'pdftotext', ['-raw', '-enc', 'UTF-8', '-', '-']);
      assert.match(text, /Unavailable reference label/);
      assert.ok(!text.includes(origin + '/l/'));
      const rects = await linkRects(pdf);
      assert.equal(rects.filter(({ url }) => url === email).length, 1);
      assert.equal(rects.filter(({ url }) => url === phone).length, 1);
      const areas = (items) => items.map(({ number, rect }) => ({ number, rect }));
      assert.ok(rects.every(({ url }) => [primary, repeated, email, phone].includes(url)));
      if (index === 0) {
        clean = areas(rects.filter(({ url }) => url === link));
        continue;
      }
      const wrapped = rects.filter(({ url }) => url === primary);
      const repeat = rects.filter(({ url }) => url === repeated);
      assert.ok(wrapped.length > 1);
      assert.equal(repeat.length, 1);
      assert.deepEqual(areas([...wrapped, ...repeat]), clean);
      if (index === 1) copyRects = [areas(wrapped), areas(repeat)];
      else assert.deepEqual([areas(wrapped), areas(repeat)], copyRects);
    }
    assert.deepEqual(fileRequests, []);
  } finally {
    try {
      await browser?.close();
    } finally {
      await rm(folder, { recursive: true, force: true });
    }
  }
});

test('rejects unsupported packages and unsafe annotations without leaving artifacts', async () => {
  const folder = await mkdtemp(join(tmpdir(), 'pdf-stage-denial-'));
  try {
    const valid = bundle(0);
    const unsafe = bundle(0);
    unsafe.document.destinations[0].destination = 'file:///private';
    const aliases = bundle(0);
    aliases.document.root.children[0].children[3].link = 'project-href';
    const badPresentation = bundle(0);
    badPresentation.document.root.children[0].children[0].presentation = 'Timeline';
    for (const input of [
      { ...valid, formatVersion: 2 },
      { ...valid, restoration: {} },
      unsafe,
      aliases,
      badPresentation,
    ]) {
      assert.equal(run(folder, randomUUID(), input).status, 1);
    }
    assert.deepEqual(await readdir(folder), []);
  } finally {
    await rm(folder, { recursive: true, force: true });
  }
});
