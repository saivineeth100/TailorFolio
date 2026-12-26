import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { before, test } from 'node:test';
import fixture from '../fixtures/print-v1.json' with { type: 'json' };
import environment from '../fixtures/evidence-v1.json' with { type: 'json' };
import manifest from './package.json' with { type: 'json' };
import { browserVersion, inspectPdf, launchFixtureBrowser } from './check-output.mjs';

const faces = [
  { name: 'noto-sans', subset: 'latin', pdf: 'NotoSans-Regular' },
  { name: 'noto-sans-devanagari', subset: 'devanagari', pdf: 'NotoSansDevanagari-Regular' },
  { name: 'noto-sans-telugu', subset: 'telugu', pdf: 'NotoSansTelugu-Regular' },
];

async function fontRule({ name, subset }) {
  const packageName = '@fontsource/' + name;
  const directory = new URL('./node_modules/' + packageName + '/', import.meta.url);
  const info = JSON.parse(await readFile(new URL('package.json', directory), 'utf8'));
  console.log(packageName, info.version, info.license, subset, '400 normal');
  assert.equal(info.version, manifest.devDependencies[packageName]);
  assert.equal(info.license, 'OFL-1.1');
  const bytes = await readFile(
    new URL('files/' + name + '-' + subset + '-400-normal.woff2', directory),
  );
  return `@font-face {
    font-family: ${subset};
    src: url(data:font/woff2;base64,${bytes.toString('base64')}) format("woff2");
  }`;
}

async function printFixture() {
  console.log(
    fixture.revision,
    'Chromium pin',
    browserVersion,
    'Playwright',
    manifest.devDependencies['playwright-core'],
  );
  const rules = await Promise.all(faces.map(fontRule));
  const browser = await launchFixtureBrowser('print');
  try {
    console.log('Running Chromium', browser.version());
    const page = await browser.newPage({
      locale: environment.locale,
      timeZoneId: environment.timeZone,
      offline: true,
      serviceWorkers: 'block',
      javaScriptEnabled: false,
    });
    await page.emulateMedia({ media: 'print' });
    await page.setContent(`<!doctype html><meta charset="utf-8">
 <meta http-equiv="Content-Security-Policy" content="default-src 'none'; font-src data:; style-src 'unsafe-inline'">
 <style>
 ${rules.join('\n')}
 @page { size: A4; margin: 20mm; }
 body { margin:0; font: 24px/1.6 latin, devanagari, telugu; }
 section + section { break-before: page; }
 </style><body></body>`);
    const loaded = await page.evaluate(async (pages) => {
      for (const lines of pages) {
        const section = document.createElement('section');
        for (const text of lines) {
          const row = document.createElement('p');
          row.textContent = text;
          section.append(row);
        }
        document.body.append(section);
      }
      await document.fonts.ready;
      return [...document.fonts]
        .filter((face) => face.status === 'loaded')
        .map((face) => face.family);
    }, fixture.pages);
    assert.deepEqual(loaded.sort(), faces.map((face) => face.subset).sort());
    return await page.pdf({ preferCSSPageSize: true, tagged: true });
  } finally {
    await browser.close();
  }
}

let pdf;
before(
  async () => {
    pdf = await printFixture();
  },
  { timeout: 60000 },
);

test('print-v1 preserves two pages of selectable text in reading order', () => {
  const text = inspectPdf(pdf, 'pdftotext', ['-raw', '-enc', 'UTF-8', '-', '-']);
  // Poppler terminates every page, including empty ones, with a form feed.
  const pages = text.split('\f');
  assert.equal(pages.pop(), '');
  assert.equal(pages.length, 2);
  assert.equal(fixture.pages.length, 2);
  for (const [i, page] of pages.entries()) {
    const lines = page.trim().split(/\r?\n/);
    assert.deepEqual(
      lines,
      fixture.pages[i],
      'Unexpected text or reading order on page ' + (i + 1),
    );
  }
});

test('print-v1 embeds the pinned font subsets with Unicode maps', () => {
  const report = inspectPdf(pdf, 'pdffonts', ['-']);
  const rows = report.trim().split('\n').slice(2);
  const names = rows.map((row) => {
    // Poppler's last five columns are embedded, subset, Unicode map and object ID.
    assert.match(row, /\s+yes\s+yes\s+yes\s+\d+\s+\d+\s*$/);
    return row
      .trim()
      .split(/\s+/)[0]
      .replace(/^[A-Z]{6}\+/, '');
  });
  assert.deepEqual(names.sort(), faces.map((face) => face.pdf).sort());
});
