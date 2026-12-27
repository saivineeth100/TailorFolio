import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtemp, readFile, readdir, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { randomUUID } from 'node:crypto';
import { test } from 'node:test';
import { inspectPdf } from './print-runtime.mjs';

const executable = resolve(
  '../backend/src/TailorFolio.RenderWorker/bin/Debug/net11.0/TailorFolio.RenderWorker.dll',
);
const script = resolve('render-pdf.mjs');
const assets = resolve('dist/print-worker/browser');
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
      const path = join(folder, job.replaceAll('-', ''), 'resume.pdf');
      const pdf = await readFile(path);
      const report = inspectPdf(pdf, 'pdfinfo', ['-']);
      assert.match(report, size === 0 ? /Page size:.*\(A4\)/ : /Page size:.*\(letter\)/i);
      assert.ok(Number(/^Pages:\s+(\d+)/m.exec(report)[1]) > 1);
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
      assert.deepEqual(await readFile(path), pdf);
      assert.equal(run(folder, job, bundle(1 - size)).status, 1);
    }
  } finally {
    await rm(folder, { recursive: true, force: true });
  }
});

test('rejects unsupported packages and unsafe annotations without leaving artifacts', async () => {
  const folder = await mkdtemp(join(tmpdir(), 'pdf-stage-denial-'));
  try {
    const valid = bundle(0);
    const unsafe = bundle(0);
    unsafe.document.destinations[0].destination = 'file:///private';
    const badPresentation = bundle(0);
    badPresentation.document.root.children[0].children[0].presentation = 'Timeline';
    for (const input of [
      { ...valid, formatVersion: 2 },
      { ...valid, restoration: {} },
      unsafe,
      badPresentation,
    ]) {
      assert.equal(run(folder, randomUUID(), input).status, 1);
    }
    assert.deepEqual(await readdir(folder), []);
  } finally {
    await rm(folder, { recursive: true, force: true });
  }
});
