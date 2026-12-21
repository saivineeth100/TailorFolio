import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { readFile } from 'node:fs/promises';
import { test } from 'node:test';
import packagedChromium from '@sparticuz/chromium';
import { chromium } from 'playwright-core';
import fixture from '../fixtures/print-v1.json' with { type: 'json' };
import environment from '../fixtures/evidence-v1.json' with { type: 'json' };
import manifest from './package.json' with { type: 'json' };

const browserVersion = '158.0.8127.0';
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
  // The package reuses TMPDIR/chromium if present. Only run in the isolated staging directory.
  assert.ok(
    process.env.TMPDIR && process.env.TMPDIR === process.env.HOME,
    'Run scripts/verify.sh print',
  );
  assert.equal(process.platform, 'linux');
  assert.equal(process.arch, 'x64');
  const rules = await Promise.all(faces.map(fontRule));
  const executablePath = await packagedChromium.executablePath();
  const browser = await chromium.launch({ executablePath });
  try {
    console.log('Running Chromium', browser.version());
    assert.equal(browser.version(), browserVersion);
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

function checkText(text) {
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
}

function checkFonts(report) {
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
}

test(
  'print-v1 embeds the pinned fonts and preserves two pages of selectable text',
  { timeout: 60000 },
  async () => {
    const input = await printFixture();
    const options = { input, encoding: 'utf8', timeout: 10000 };
    const text = execFileSync('pdftotext', ['-raw', '-enc', 'UTF-8', '-', '-'], options);
    checkText(text);
    const fonts = execFileSync('pdffonts', ['-'], options);
    checkFonts(fonts);
  },
);

test('reject missing, extra or reordered pages, lost glyphs and unembedded fonts', () => {
  const [first, second] = fixture.pages.map((lines) => lines.join('\n') + '\f');
  assert.throws(() => checkText(first));
  assert.throws(() => checkText(first + second + '\f'));
  assert.throws(() => checkText(second + first));
  assert.throws(() => checkText((first + second).replace(/\p{Script=Telugu}/u, '\ufffd')));
  const rows = faces.map((face) => face.pdf + ' CID TrueType Identity-H yes yes yes 4 0');
  const report = ['name', '----', ...rows].join('\n');
  checkFonts(report);
  assert.throws(() => checkFonts(report.replace('yes yes yes', 'no yes yes')));
  assert.throws(() => checkFonts(report.replace('yes yes yes', 'yes yes no')));
  assert.throws(() => checkFonts(report.replace(faces[0].pdf, 'Fallback')));
});
