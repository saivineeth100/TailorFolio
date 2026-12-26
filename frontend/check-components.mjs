import assert from 'node:assert/strict';
import { mkdir, writeFile } from 'node:fs/promises';
import { basename } from 'node:path';
import { after, before, test } from 'node:test';
import corpus from '../fixtures/components-v1.json' with { type: 'json' };
import environment from '../fixtures/evidence-v1.json' with { type: 'json' };
import { inspectPdf, launchFixtureBrowser } from './check-output.mjs';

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
          },
        });
      }
      const asset = url.pathname === '/' ? 'index.html' : basename(url.pathname);
      if (!/^[\w.-]+$/.test(asset) || asset === '.' || asset === '..') return route.abort();
      return route.fulfill({ path: 'dist/component-check/browser/' + asset });
    });
    await page.goto(origin);
    await page.locator('article[aria-label="Resume"]').waitFor();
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
