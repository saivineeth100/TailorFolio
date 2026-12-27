import { readdir } from 'node:fs/promises';
import { join } from 'node:path';
import { stdin, stdout } from 'node:process';
import { inspectPdf, launchPrintBrowser } from './print-runtime.mjs';
import { printFontFindings } from './print-fonts.mjs';

const origin = 'https://print-worker.invalid';
const inputLimit = 4 * 1024 * 1024;
const roles = new Set([
  'Document',
  'Page',
  'Header',
  'Footer',
  'Group',
  'Section',
  'Columns',
  'Column',
  'Sidebar',
  'Article',
  'Heading',
  'Text',
  'Detail',
  'Label',
  'List',
  'ListItem',
  'Date',
  'Link',
  'Space',
]);
const presentations = new Map([
  ['Record', 'Article'],
  ['Timeline', 'Article'],
  ['RuledBlock', 'Article'],
  ['DisplayHeading', 'Heading'],
  ['WrappingRow', 'Group'],
  ['SpacedRow', 'Group'],
  ['Stack', 'Group'],
  ['DateRow', 'Group'],
  ['Tag', 'Article'],
]);
const styleFields = {
  color: ['hex'],
  font: ['face'],
  length: ['unit', 'value'],
  number: ['value'],
  paper: ['size'],
  orientation: ['orientation'],
  bullet: ['marker'],
  underline: ['enabled'],
  reference: ['token'],
};
const assetTypes = { js: 'text/javascript', css: 'text/css', woff2: 'font/woff2' };

function check(condition) {
  if (!condition) throw new Error('Print validation failed.');
}

function record(value, keys) {
  return (
    value &&
    typeof value === 'object' &&
    !Array.isArray(value) &&
    Object.keys(value).every((key) => keys.includes(key))
  );
}

function styles(value) {
  check(value && typeof value === 'object' && !Array.isArray(value));
  for (const token of Object.values(value)) {
    const keys = Object.hasOwn(styleFields, token?.$type) && styleFields[token.$type];
    check(
      keys &&
        record(token, ['$type', ...keys]) &&
        keys.every((key) =>
          key === 'face'
            ? record(token.face, ['id', 'version']) &&
              typeof token.face.id === 'string' &&
              Number.isSafeInteger(token.face.version)
            : ['number', 'string', 'boolean'].includes(typeof token[key]),
        ),
    );
  }
}

function approvedDestination(value) {
  check(typeof value === 'string' && !/[\x00-\x20]/.test(value));
  const url = new URL(value);
  check(
    ['http:', 'https:', 'mailto:', 'tel:'].includes(url.protocol) && !url.username && !url.password,
  );
  return url.href;
}

async function readPackage() {
  const chunks = [];
  let size = 0;
  for await (const chunk of stdin) {
    size += chunk.length;
    check(size <= inputLimit);
    chunks.push(chunk);
  }
  const bundle = JSON.parse(
    new TextDecoder('utf-8', { fatal: true }).decode(Buffer.concat(chunks)),
  );
  check(record(bundle, ['formatVersion', 'document']) && bundle.formatVersion === 1);
  const document = bundle.document;
  check(
    record(document, ['root', 'page', 'destinations']) &&
      document.root?.role === 'Document' &&
      Array.isArray(document.destinations),
  );
  styles(document.page);

  const destinations = new Map();
  for (const entry of document.destinations) {
    check(
      record(entry, ['handle', 'destination']) &&
        typeof entry.handle === 'string' &&
        !destinations.has(entry.handle),
    );
    destinations.set(entry.handle, approvedDestination(entry.destination));
  }
  const handles = new Set();
  const text = [];
  const links = [];
  function visit(element, depth) {
    check(
      depth <= 64 &&
        handles.size < 8192 &&
        record(element, [
          'handle',
          'role',
          'children',
          'text',
          'level',
          'weight',
          'keepWithNext',
          'variant',
          'presentation',
          'link',
          'style',
        ]) &&
        typeof element.handle === 'string' &&
        element.handle.length > 0 &&
        !handles.has(element.handle) &&
        roles.has(element.role) &&
        Array.isArray(element.children),
    );
    handles.add(element.handle);
    styles(element.style);
    check(element.text == null || typeof element.text === 'string');
    check(element.variant == null || typeof element.variant === 'string');
    check(element.presentation == null || presentations.get(element.presentation) === element.role);
    check(
      element.level == null ||
        (Number.isInteger(element.level) && element.level >= 1 && element.level <= 6),
    );
    check(element.weight == null || typeof element.weight === 'number');
    check(element.keepWithNext == null || typeof element.keepWithNext === 'boolean');
    check(element.link == null || (element.role === 'Link' && destinations.has(element.link)));
    if (element.text?.trim()) text.push({ handle: element.handle, text: element.text });
    if (element.link != null) links.push(destinations.get(element.link));
    for (const child of element.children) visit(child, depth + 1);
  }
  visit(document.root, 0);
  check(text.length > 0);
  return { document, text, links };
}

async function assets(directory) {
  const map = new Map([['/', { path: join(directory, 'index.html'), contentType: 'text/html' }]]);
  for (const part of ['', 'media']) {
    const folder = join(directory, part);
    for (const item of await readdir(folder, { withFileTypes: true })) {
      if (!item.isFile() || !/^[\w.-]+\.(js|css|woff2)$/.test(item.name)) continue;
      const contentType = assetTypes[item.name.split('.').at(-1)];
      map.set('/' + (part ? part + '/' : '') + item.name, {
        path: join(folder, item.name),
        contentType,
      });
    }
  }
  return map;
}

function comparable(value) {
  // Layout whitespace and browser-generated unordered-list markers are presentation only.
  return value
    .normalize('NFC')
    .replace(/^\s*[\u2022\u25e6\u25aa]\s*/gmu, '')
    .replace(/\s/gu, '');
}

function sameUrls(a, b) {
  return [...new Set(a)].sort().join('\n') === [...new Set(b)].sort().join('\n');
}

function inspect(pdf, plan, input) {
  const report = inspectPdf(pdf, 'pdfinfo', ['-f', '1', '-l', String(plan.length), '-box', '-']);
  check(Number(/^Pages:\s+(\d+)/m.exec(report)?.[1]) === plan.length);
  const pointsPerMillimeter = 72 / 25.4;
  const sizes = [...report.matchAll(/^Page\s+\d+ size:\s+([\d.]+) x ([\d.]+) pts/gm)];
  check(
    sizes.length === plan.length &&
      sizes.every(
        ([, width, height], index) =>
          Math.abs(Number(width) - Number.parseFloat(plan[index].width) * pointsPerMillimeter) <
            2 &&
          Math.abs(Number(height) - Number.parseFloat(plan[index].height) * pointsPerMillimeter) <
            2,
      ),
  );
  const extracted = inspectPdf(pdf, 'pdftotext', ['-raw', '-enc', 'UTF-8', '-', '-']).split('\f');
  check(
    extracted.pop() === '' &&
      extracted.length === plan.length &&
      extracted.every((page, index) => comparable(page) === comparable(plan[index].text)) &&
      comparable(extracted.join('')) === comparable(input.text.map(({ text }) => text).join(' ')),
  );
  const annotations = inspectPdf(pdf, 'pdfinfo', ['-url', '-']);
  const links = [...annotations.matchAll(/^\s*(\d+)\s+Annotation\s+(\S.*)$/gm)];
  check(
    links.every(([, page]) => Number(page) >= 1 && Number(page) <= plan.length) &&
      plan.every((page, index) =>
        sameUrls(
          page.links,
          links
            .filter(([, number]) => Number(number) === index + 1)
            .map(([, , href]) => approvedDestination(href.trim())),
        ),
      ) &&
      sameUrls(
        input.links,
        plan.flatMap((page) => page.links),
      ),
  );
}

async function render(input, files) {
  const browser = await launchPrintBrowser();
  try {
    const page = await browser.newPage({
      offline: true,
      serviceWorkers: 'block',
      locale: 'en-IN',
      timezoneId: 'Asia/Kolkata',
      viewport: { width: 1280, height: 1280 },
      reducedMotion: 'reduce',
    });
    const errors = [];
    page.setDefaultTimeout(20000);
    page.on('pageerror', () => errors.push('page'));
    await page.route('**/*', async (route) => {
      const url = new URL(route.request().url());
      if (url.origin !== origin || url.search || route.request().method() !== 'GET') {
        errors.push('request');
        return route.abort();
      }
      if (url.pathname === '/approved-document.json')
        return route.fulfill({ json: input.document });
      const file = files.get(url.pathname);
      if (!file) {
        errors.push('asset');
        return route.abort();
      }
      return route.fulfill({
        ...file,
        headers: {
          'Content-Security-Policy':
            "default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; font-src 'self'; connect-src 'self'; base-uri 'self'; form-action 'none'",
        },
      });
    });
    await page.emulateMedia({ media: 'print' });
    await page.goto(origin);
    const result = page.locator('.print-pages:not(.planning), [data-print-issue]');
    await result.first().waitFor({ state: 'attached' });
    check((await page.locator('[data-print-issue]').count()) === 0);
    const plan = await page.locator('[data-print-surface]').evaluateAll((surfaces) =>
      surfaces.map((surface) => ({
        width: surface.style.width,
        height: surface.style.minHeight,
        text: surface.textContent,
        links: [...surface.querySelectorAll('a[href]')].map((anchor) => anchor.href),
      })),
    );
    check(
      plan.length > 0 &&
        plan.every(({ width, height }) => width.endsWith('mm') && height.endsWith('mm')),
    );
    const fonts = await printFontFindings(page, input.text);
    check(fonts.every(({ code }) => code === 'FONT_SUBSTITUTION'));
    const pdf = await page.pdf({
      width: plan[0].width,
      height: plan[0].height,
      tagged: true,
      printBackground: true,
      displayHeaderFooter: false,
      scale: 1,
    });
    check(!errors.length && pdf.length <= 32 * 1024 * 1024);
    inspect(pdf, plan, input);
    return pdf;
  } finally {
    await browser.close();
  }
}

try {
  const input = await readPackage();
  const pdf = await render(input, await assets(process.argv[2]));
  stdout.write(pdf);
} catch {
  // Normal diagnostics never include the private payload, links, file names or extraction output.
  process.stderr.write('Approved PDF rendering or verification failed.\n');
  process.exitCode = 1;
}
