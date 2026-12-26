import assert from 'node:assert/strict';
import { mkdir, writeFile } from 'node:fs/promises';
import { basename } from 'node:path';
import { after, before, test } from 'node:test';
import corpus from '../fixtures/components-v1.json' with { type: 'json' };
import environment from '../fixtures/evidence-v1.json' with { type: 'json' };
import printFixture from '../fixtures/print-v1.json' with { type: 'json' };
import { inspectPdf, launchFixtureBrowser } from './check-output.mjs';
import { printFontFindings } from './print-fonts.mjs';

const origin = 'https://component-check.invalid';
const forbidden = Object.values(corpus.restricted);
const linkName = corpus.project.caption;
const ordinaryText = [
  'Projects',
  corpus.project.name,
  'Role: ' + corpus.project.role,
  corpus.project.start + ' - ' + corpus.project.end,
  linkName,
  corpus.project.overview,
  corpus.project.name,
  corpus.project.overview,
  linkName,
].join(' ');
const ordinaryAccess = [
  'heading "Projects" [level=2]',
  'heading "' + corpus.project.name + '" [level=3]',
  'link "' + linkName + '"',
  'heading "' + corpus.project.name + '" [level=2]',
  'link "' + linkName + '"',
];
const longWord = 'route'.repeat(60);
const longAddress = corpus.project.links + '/' + longWord;

let browser;
before(async () => {
  browser = await launchFixtureBrowser('components');
});
after(() => browser?.close());

function entry(id, kind, fields) {
  const policies = Object.fromEntries(
    Object.keys(fields).map((key) => [key, { visibility: 'Eligible', manualOnly: false }]),
  );
  return { id, kind, fields, policies };
}

const empty = [
  entry('contact', 'Contact', { label: 'Empty contact' }),
  entry('cert', 'Certification', {}),
];
const standard = entry('project', 'Project', corpus.project);
const restricted = entry('project', 'Project', { ...corpus.project, ...corpus.restricted });
restricted.policies.context.visibility = 'Hidden';
const long = entry('project', 'Project', {
  ...corpus.project,
  overview: 'Connected stations along ' + longWord + '.',
  links: longAddress,
  caption: '',
});

async function render(entries, verify, options = {}) {
  const context = await browser.newContext({
    viewport: { width: options.width ?? 960, height: 900 },
    deviceScaleFactor: 1,
    locale: environment.locale,
    timeZoneId: environment.timeZone,
    serviceWorkers: 'block',
    reducedMotion: 'reduce',
  });
  try {
    const page = await context.newPage();
    const errors = [];
    page.on('pageerror', (error) => errors.push(error.message));
    await page.route('**/*', (route) => {
      const url = new URL(route.request().url());
      if (url.origin !== origin) return route.abort();
      if (url.pathname === '/component-corpus.json') {
        return route.fulfill({
          json: {
            entries,
            recipe: corpus.recipe,
            accent: options.accent ?? corpus.colors.accent,
            local: options.local ?? corpus.colors.local,
            printDocument: options.printDocument,
            paginate: options.paginate,
          },
        });
      }
      const asset = url.pathname === '/' ? 'index.html' : basename(url.pathname);
      if (!/^[\w.-]+$/.test(asset) || asset === '.' || asset === '..') return route.abort();
      const directory = url.pathname === '/media/' + asset ? 'media/' : '';
      return route.fulfill({ path: 'dist/component-check/browser/' + directory + asset });
    });
    await page.goto(origin);
    const ready = options.paginate
      ? '.print-pages:not(.planning), [data-print-issue="NO_LEGAL_BREAK"], [data-print-issue="PAGINATION_LIMIT"]'
      : options.printDocument
        ? '[data-print-surface]'
        : 'article[aria-label="Resume"]';
    await page.locator(ready).waitFor();
    await page.evaluate(() => document.fonts.ready.then(() => undefined));
    await verify(page);
    assert.deepEqual(errors, []);
  } finally {
    await context.close();
  }
}

function requirePublic(value) {
  for (const marker of forbidden) {
    assert.ok(!value.includes(marker), 'Restricted content reached recipient output');
  }
}

async function requireReadingOrder(page, expected) {
  const snapshot = await page.locator('main').ariaSnapshot();
  requirePublic(snapshot);
  const names = snapshot
    .split('\n')
    .map((line) => line.trim())
    .filter((line) => /^- (heading|link) /.test(line))
    .map((line) => line.slice(2).replace(/:$/, ''));
  assert.deepEqual(names, expected);
}

async function printText(page) {
  const pdf = await page.pdf({ format: 'A4', tagged: true, printBackground: true });
  const text = inspectPdf(pdf, 'pdftotext', ['-raw', '-enc', 'UTF-8', '-', '-']);
  requirePublic(text);
  return text.replace(/\s+/g, ' ').trim();
}

function toRgb(hex) {
  return (
    'rgb(' +
    hex
      .slice(1)
      .match(/../g)
      .map((pair) => Number.parseInt(pair, 16))
      .join(', ') +
    ')'
  );
}

async function headingContrast(heading) {
  const [color, surface] = await heading.evaluate((node) => {
    const foreground = getComputedStyle(node).color;
    for (let ancestor = node; ancestor; ancestor = ancestor.parentElement) {
      const background = getComputedStyle(ancestor).backgroundColor;
      if (background !== 'rgba(0, 0, 0, 0)') return [foreground, background];
    }
    return [foreground, 'rgb(255, 255, 255)'];
  });
  const values = [luminance(color), luminance(surface)].sort((a, b) => b - a);
  // Use the body-text minimum for both headings.
  const contrast = (values[0] + 0.05) / (values[1] + 0.05);
  assert.ok(contrast >= 4.5, 'Heading contrast is below 4.5:1');
  return color;
}

function luminance(color) {
  const channels = color.match(/\d+/g).map((value) => Number(value) / 255);
  assert.equal(channels.length, 3, 'The fixture must use opaque colors');
  const [r, g, b] = channels.map((channel) =>
    channel <= 0.04045 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4,
  );
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

async function changedPixels(page, first, second) {
  return page.evaluate(
    async ([left, right]) => {
      async function pixels(source) {
        const image = new Image();
        image.src = 'data:image/png;base64,' + source;
        await image.decode();
        const canvas = document.createElement('canvas');
        canvas.width = image.width;
        canvas.height = image.height;
        const painter = canvas.getContext('2d');
        painter.drawImage(image, 0, 0);
        return painter.getImageData(0, 0, canvas.width, canvas.height);
      }
      const [a, b] = await Promise.all([pixels(left), pixels(right)]);
      if (a.width !== b.width || a.height !== b.height) return -1;
      let changed = 0;
      for (let i = 0; i < a.data.length; i += 4) {
        if (
          a.data[i] !== b.data[i] ||
          a.data[i + 1] !== b.data[i + 1] ||
          a.data[i + 2] !== b.data[i + 2] ||
          a.data[i + 3] !== b.data[i + 3]
        )
          changed++;
      }
      return changed;
    },
    [first.toString('base64'), second.toString('base64')],
  );
}

test(
  corpus.revision + ' preserves ordinary reading order, link focus, scoped color and PDF text',
  async () => {
    await render([standard], async (page) => {
      await requireReadingOrder(page, ordinaryAccess);
      const builtin = page.locator('tf-resume-page h2');
      const custom = page.locator('.custom h2');
      assert.equal(await headingContrast(builtin), toRgb(corpus.colors.accent));
      assert.equal(await headingContrast(custom), toRgb(corpus.colors.local));
      const links = await page.getByRole('link', { name: linkName, exact: true }).all();
      for (const link of links) {
        assert.equal(await link.getAttribute('href'), corpus.project.links);
        await page.keyboard.press('Tab');
        assert.ok(
          await link.evaluate(
            (node) =>
              node.matches(':focus-visible') && getComputedStyle(node).outlineStyle !== 'none',
          ),
        );
      }
      assert.equal(await printText(page), ordinaryText);
    });
    await render(
      [standard],
      async (page) => {
        assert.equal(
          await headingContrast(page.locator('tf-resume-page h2')),
          toRgb(corpus.colors.saved),
        );
        assert.equal(await headingContrast(page.locator('.custom h2')), toRgb(corpus.colors.local));
      },
      { accent: corpus.colors.saved },
    );
  },
);

test('empty and restricted inputs leave no headings, pixels or extracted private text', async () => {
  let reference;
  await render([standard], async (page) => {
    reference = await page.locator('main').screenshot({ animations: 'disabled' });
  });
  await render([restricted, ...empty], async (page) => {
    requirePublic(await page.locator('main').innerHTML());
    await requireReadingOrder(page, ordinaryAccess);
    assert.equal(await printText(page), ordinaryText);
    const unchanged = await page.locator('main').screenshot({ animations: 'disabled' });
    assert.equal(
      await changedPixels(page, reference, unchanged),
      0,
      'Hidden or empty fields changed the picture',
    );
  });
  await render(empty, async (page) => {
    await requireReadingOrder(page, []);
    assert.equal(await page.locator('main section, main img, main .details').count(), 0);
    assert.equal(await printText(page), '');
  });
  await mkdir('artifacts/component-check', { recursive: true });
  await writeFile('artifacts/component-check/ordinary.png', reference);
});

const serif = { $type: 'font', face: { id: 'serif', version: 1 } };
const run = printFixture.pages[0][2];
const paragraph = Array(5).fill(run).join(' / ');

function paperDocument(size, margin, text = paragraph) {
  const mm = (value) => ({ $type: 'length', value, unit: 0 });
  const element = (handle, role, children, details = {}) => ({
    handle,
    role,
    style: {},
    children,
    ...details,
  });
  const heading = element('heading', 'Heading', [], {
    text: printFixture.pages[0][0],
    style: { HeadingFont: serif, HeadingWeight: { $type: 'number', value: 600 } },
  });
  const body = element('body', 'Text', [], { text, style: { BodyFont: serif } });
  const aside = element('aside', 'Text', [], { text: printFixture.pages[1][0] });
  const columns = element(
    'columns',
    'Columns',
    [
      element('main', 'Column', [heading, body], { weight: 2 }),
      element('sidebar', 'Sidebar', [aside]),
    ],
    { style: { ColumnGap: mm(6) } },
  );
  return {
    root: element('root', 'Document', [element('page', 'Page', [columns])]),
    page: {
      Paper: { $type: 'paper', size },
      MarginLeft: mm(margin),
      MarginRight: mm(margin),
      HeaderReserve: mm(6),
      FooterReserve: mm(6),
    },
    destinations: [],
  };
}

async function measurePaper(page) {
  await page.emulateMedia({ media: 'print' });
  await page.locator('button.measure').evaluate((button) => button.click());
  await page.waitForFunction(() => document.querySelector('output').textContent.trim());
  return JSON.parse(await page.locator('output').textContent());
}

function fragment(measurement, handle) {
  return measurement.fragments.find((item) => item.handle === handle);
}

test('measures A4 and Letter paper, preserves columns and rewraps shaped text at a new width', async () => {
  let heightAtA4;
  await render(
    [],
    async (page) => {
      const measured = await measurePaper(page);
      assert.deepEqual(measured.geometry, {
        width: 210,
        height: 297,
        top: 21,
        right: 15,
        bottom: 21,
        left: 15,
      });
      const main = fragment(measured, 'main');
      const sidebar = fragment(measured, 'sidebar');
      const pixels = (mm) => mm * (96 / 25.4);
      assert.ok(Math.abs(main.box.width - pixels(116)) < 0.05);
      assert.ok(Math.abs(main.box.x - pixels(15)) < 0.05);
      assert.ok(Math.abs(main.box.y - pixels(21)) < 0.05);
      assert.ok(sidebar.box.x > main.box.x + main.box.width);
      heightAtA4 = fragment(measured, 'body').box.height;
      const findings = await printFontFindings(page, measured.fragments);
      assert.equal(findings.length, 1, JSON.stringify(findings));
      assert.equal(findings[0].handle, 'body');
      assert.equal(findings[0].code, 'FONT_SUBSTITUTION');
      assert.deepEqual(findings[0].fallbacks.sort(), ['Noto Sans Devanagari', 'Noto Sans Telugu']);
      const { width, height } = measured.geometry;
      const pdf = await page.pdf({ width: width + 'mm', height: height + 'mm', tagged: true });
      const pages = inspectPdf(pdf, 'pdftotext', ['-raw', '-enc', 'UTF-8', '-', '-']).split('\f');
      assert.equal(pages.pop(), '');
      assert.equal(pages.length, 1);
      assert.equal(
        pages[0].replace(/\s+/g, ' ').trim(),
        [printFixture.pages[0][0], paragraph, printFixture.pages[1][0]].join(' '),
      );
      const faces = inspectPdf(pdf, 'pdffonts', ['-']);
      assert.match(faces, /NotoSerif/);
      assert.match(faces, /NotoSansDevanagari/);
      assert.match(faces, /NotoSansTelugu/);
      assert.ok(
        faces
          .trim()
          .split('\n')
          .slice(2)
          .every((row) => /\byes\s+yes\s+yes\s+\d+\s+\d+\s*$/.test(row)),
      );
    },
    { width: 360, printDocument: paperDocument(0, 15) },
  );

  await render(
    [],
    async (page) => {
      const measured = await measurePaper(page);
      assert.equal(measured.geometry.width, 215.9);
      assert.equal(measured.geometry.height, 279.4);
      const narrow = fragment(measured, 'body');
      assert.ok(narrow.box.height > heightAtA4, 'The narrower column should wrap to more lines');
    },
    { printDocument: paperDocument(1, 48) },
  );
});

test('flags the fragment when text needs a font outside the approved stack', async () => {
  await render(
    [],
    async (page) => {
      const measured = await measurePaper(page);
      assert.deepEqual(await printFontFindings(page, measured.fragments), [
        { code: 'TEXT_UNRENDERABLE', handle: 'body' },
      ]);
    },
    { printDocument: paperDocument(0, 15, 'Unsupported glyph: \u6f22') },
  );
});

const mm = (value) => ({ $type: 'length', value, unit: 0 });
const lineStyle = {
  BodySize: { $type: 'length', value: 12.75, unit: 1 },
  HeadingSize: { $type: 'length', value: 12.75, unit: 1 },
  LineHeight: { $type: 'number', value: 1 },
};

function semantic(handle, role, children = [], text, details = {}) {
  return { handle, role, children, text, style: lineStyle, ...details };
}

function paginatedDocument(children, size = 0, verticalMargin = 15) {
  return {
    root: semantic('document', 'Document', [semantic('page', 'Page', children)]),
    page: {
      Paper: { $type: 'paper', size },
      MarginTop: mm(verticalMargin),
      MarginBottom: mm(verticalMargin),
      HeaderReserve: mm(6),
      FooterReserve: mm(6),
    },
    destinations: [],
  };
}

async function extractedPages(page, size) {
  const paper =
    size === 0 ? { width: '210mm', height: '297mm' } : { width: '215.9mm', height: '279.4mm' };
  const pdf = await page.pdf({ ...paper, tagged: true, printBackground: true });
  const pages = inspectPdf(pdf, 'pdftotext', ['-raw', '-enc', 'UTF-8', '-', '-']).split('\f');
  assert.equal(pages.pop(), '');
  return pages.map((text) => text.trim());
}

test('paginates the same complete records on A4 and Letter and offers a one-page suggestion', async () => {
  const sizes = [6, 5, 24, 13, 7];
  const groups = sizes.map((lines, index) =>
    semantic('record-' + index, 'Article', [
      semantic('heading-' + index, 'Heading', [], 'Record ' + index),
      semantic(
        'text-' + index,
        'Text',
        [],
        Array.from({ length: lines - 1 }, (_, line) => 'Description ' + index + '.' + line).join(
          '\n',
        ),
      ),
    ]),
  );
  const section = semantic('certificates', 'Section', [
    semantic('certificates-title', 'Heading', [], 'Certificates'),
    groups[4],
  ]);
  const expected = groups.flatMap(({ children }) =>
    children.flatMap(({ text }) => text.split('\n')),
  );
  expected.splice(
    sizes.slice(0, 4).reduce((total, size) => total + size, 0),
    0,
    'Certificates',
  );
  for (const size of [0, 1]) {
    await render(
      [],
      async (page) => {
        const paper = page.locator('[data-print-surface]');
        assert.equal(await paper.count(), size + 1);
        assert.equal(await page.locator('[data-print-issue="PAGE_GOAL_EXCEEDED"]').count(), size);
        if (size) {
          assert.match(
            await page.locator('[data-print-issue="PAGE_GOAL_EXCEEDED"]').textContent(),
            /height by at least [\d.]+ mm/,
          );
          assert.deepEqual(
            (await paper.nth(1).getByRole('heading').allTextContents()).map((text) => text.trim()),
            ['Certificates', 'Record 4'],
          );
        }
        const pdf = await extractedPages(page, size);
        assert.equal(pdf.length, size + 1);
        assert.deepEqual(pdf.join('\n').split('\n'), expected);
      },
      { printDocument: paginatedDocument([...groups.slice(0, 4), section], size), paginate: true },
    );
  }
});

test('breaks an oversized bullet on shaped lines with one marker and exact source range coverage', async () => {
  const wording = Array.from({ length: 150 }, (_, index) => 'Entry' + index + ' ' + run).join(
    ' / ',
  );
  const bullet = semantic('long-bullet', 'ListItem', [], wording);
  const article = semantic('oversized-article', 'Article', [
    semantic('role', 'Heading', [], 'Experience'),
    semantic('employer', 'Text', [], 'Example company', { keepWithNext: true }),
    semantic('dates', 'Date', [], '2024'),
    semantic('bullets', 'List', [bullet]),
  ]);
  const leadIn = semantic('lead-in', 'Text', [], Array(53).fill('Earlier entry').join('\n'));
  await render(
    [],
    async (page) => {
      const parts = page.locator('[data-print-surface] [data-print-fragment="long-bullet"]');
      assert.ok((await parts.count()) > 1);
      const fragments = await parts.evaluateAll((items) =>
        items.map((item) => ({
          text: item.textContent,
          start: Number(item.getAttribute('data-print-start')),
          end: Number(
            item.getAttribute('data-print-end') ??
              Number(item.getAttribute('data-print-start')) + item.textContent.length,
          ),
          marker: getComputedStyle(item).listStyleType,
        })),
      );
      assert.equal(fragments.map(({ text }) => text).join(''), wording);
      const boundaries = new Set(
        Array.from(new Intl.Segmenter().segment(wording), ({ index }) => index),
      );
      assert.ok(
        fragments.every(
          ({ start }, index) =>
            boundaries.has(start) && (!index || start === fragments[index - 1].end),
        ),
      );
      assert.equal(fragments[0].marker, 'disc');
      assert.ok(fragments.slice(1).every(({ marker }) => marker === 'none'));
      const pages = page.locator('[data-print-surface]');
      assert.equal(await pages.first().getByRole('heading', { name: 'Experience' }).count(), 0);
      assert.equal(await pages.nth(1).getByRole('heading', { name: 'Experience' }).count(), 1);
      assert.match(
        await pages.nth(1).textContent(),
        /Experience\s+Example company\s+2024\s+Entry0/,
      );
      const pdf = await extractedPages(page, 0);
      assert.equal(pdf.length, await pages.count());
      assert.deepEqual(
        pdf.join('\n').match(/Entry\d+/g),
        Array.from({ length: 150 }, (_, index) => 'Entry' + index),
      );
    },
    { printDocument: paginatedDocument([leadIn, article]), paginate: true },
  );
});

test('keeps sequential column and independent sidebar content in source order across pages', async () => {
  const entries = Array.from({ length: 35 }, (_, index) =>
    semantic('entry-' + index, 'Text', [], 'Item ' + index),
  );
  for (const role of ['Column', 'Sidebar']) {
    const columns = semantic('columns', 'Columns', [
      semantic('main', 'Column', entries.slice(0, 24), undefined, { weight: 2 }),
      semantic('second', role, entries.slice(24)),
    ]);
    await render(
      [],
      async (page) => {
        const paper = page.locator('[data-print-surface]');
        const firstPageSecondColumn = paper.first().locator('[data-print-fragment="second"]');
        assert.equal((await firstPageSecondColumn.locator('p').count()) > 0, role === 'Column');
        const pdf = await extractedPages(page, 0);
        assert.ok(pdf.length > 1);
        assert.deepEqual(
          pdf.join('\n').split('\n'),
          entries.map(({ text }) => text),
        );
      },
      { printDocument: paginatedDocument([columns], 0, 108), paginate: true },
    );
  }
});

test('returns a block diagnostic without mounting clipped or empty pages', async () => {
  const header = semantic('oversized', 'Header', [
    semantic('header-text', 'Text', [], 'Header text\n'.repeat(80)),
  ]);
  await render(
    [],
    async (page) => {
      const issue = page.locator('[data-print-issue="NO_LEGAL_BREAK"]');
      assert.equal(await issue.getAttribute('data-print-handle'), 'oversized');
      assert.equal(await page.locator('[data-print-surface]').count(), 0);
    },
    { printDocument: paginatedDocument([header]), paginate: true },
  );
});

test('honors explicit page boundaries and discards a trailing decorative page', async () => {
  const template = paginatedDocument([]);
  const children = [
    semantic('explicit-one', 'Page', [semantic('first', 'Text', [], 'First page')]),
    semantic('explicit-two', 'Page', [semantic('second', 'Text', [], 'Second page')]),
    semantic('explicit-decoration', 'Page', [semantic('spacer', 'Space')]),
  ];
  await render(
    [],
    async (page) => {
      assert.deepEqual(await extractedPages(page, 0), ['First page', 'Second page']);
    },
    { printDocument: { ...template, root: { ...template.root, children } }, paginate: true },
  );
});

test('long text and destinations reflow on phone and desktop in both renderers', async () => {
  for (const width of [360, 960]) {
    await render(
      [long],
      async (page) => {
        assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
        for (const selector of ['tf-resume-page', '.custom']) {
          const block = page.locator(selector);
          assert.match(await block.textContent(), new RegExp(longWord));
          assert.equal(await block.getByRole('link').getAttribute('href'), longAddress);
          assert.ok(await block.evaluate((element) => element.scrollWidth <= element.clientWidth));
        }
      },
      { width },
    );
  }
});

test('negative controls reveal changed pixels, weak contrast, inaccessible links and leaked PDF text', async () => {
  await render([standard], async (page) => {
    const root = page.locator('main');
    const reference = await root.screenshot({ animations: 'disabled' });
    await page
      .locator('.custom')
      .evaluate((node) => node.style.setProperty('--resume-ink', '#EEEEEE'));
    const changed = await root.screenshot({ animations: 'disabled' });
    assert.ok((await changedPixels(page, reference, changed)) > 0);
    await assert.rejects(headingContrast(page.locator('.custom h2')), /Heading contrast/);
    await page.locator('.custom a').evaluate((node) => node.setAttribute('aria-hidden', 'true'));
    await assert.rejects(requireReadingOrder(page, ordinaryAccess), { code: 'ERR_ASSERTION' });
    await page.locator('.custom').evaluate((node, marker) => {
      const privateText = document.createElement('p');
      privateText.textContent = marker;
      node.append(privateText);
    }, forbidden[0]);
    await assert.rejects(printText(page), /Restricted content reached recipient output/);
  });
});
