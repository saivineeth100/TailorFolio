import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { readFile, readdir } from 'node:fs/promises';
import { join } from 'node:path';
import { test } from 'node:test';
import { getDocument } from 'pdfjs-dist/legacy/build/pdf.mjs';
import { launchPrintBrowser } from './print-runtime.mjs';

const destination = 'https://example.test/approved-portfolio';
const revisionText = 'Approved delivery fixture';
const privateText = 'Private delivery fixture canary';

function sessionCookies(jar) {
  return jar
    .split(/\r?\n/)
    .filter((line) => line && (!line.startsWith('#') || line.startsWith('#HttpOnly_')))
    .map((line) => line.split('\t'))
    .filter((fields) => fields.length === 7)
    .map(([, , , , , name, value]) => name + '=' + value)
    .join('; ');
}

async function fixture(owner, workspace) {
  const record = randomUUID();
  await owner(workspace + '/profile', {
    requestId: randomUUID(),
    id: record,
    expectedVersion: 0,
    kind: 'Project',
    fields: [
      { key: 'name', value: revisionText, visibility: 'Eligible' },
      { key: 'overview', value: 'Recipient-safe approved wording.', visibility: 'Eligible' },
      { key: 'links', value: destination, visibility: 'Eligible' },
    ],
  });
  const lines = Array.from({ length: 80 }, (_, index) => 'Approved page entry ' + (index + 1));
  const draft = await owner(workspace + '/resumes', {
    requestId: randomUUID(),
    title: 'Synthetic delivery draft',
    selections: [{ record, version: 1, fields: ['name', 'overview', 'links'] }],
    originalText: [...lines, privateText],
  });
  const path = workspace + '/resumes/' + draft.id;
  const snapshot = await owner(path);
  const item = snapshot.fields.find((field) => field.target.key.value === 'overview').target.item
    .value;
  const hidden = snapshot.fields.find((field) => field.baseText === privateText).target.item.value;
  const edited = await owner(path + '/commands', {
    requestId: randomUUID(),
    expectedVersion: draft.version,
    commands: [{ action: 'hide', item: hidden, key: 'text' }],
  });
  const projects = ['first', 'second'].map((id) => ({
    id,
    component: 'project-record',
    componentVersion: 1,
    children: [],
    item,
    placement: id,
  }));
  const entries = lines.map((text, index) => {
    const row = snapshot.fields.find((field) => field.baseText === text);
    assert.ok(row, 'The delivery fixture is missing an approved text binding');
    const id = 'entry-' + index;
    return {
      id,
      component: 'text',
      componentVersion: 1,
      children: [],
      placement: id,
      item: row.target.item.value,
      fields: { text: 'text' },
    };
  });
  const content = [...projects, ...entries];
  await owner(path + '/design', {
    requestId: randomUUID(),
    expectedVersion: edited.version,
    design: {
      schema: 1,
      root: 'root',
      unplaced: [],
      nodes: [
        { id: 'root', component: 'document', componentVersion: 1, children: [{ node: 'page' }] },
        { id: 'page', component: 'page-layout', componentVersion: 1, children: [{ node: 'body' }] },
        {
          id: 'body',
          component: 'stack',
          componentVersion: 1,
          children: content.map(({ id }) => ({ node: id })),
        },
        ...content,
      ],
    },
  });
  const review = await owner(path + '/revisions/review', {});
  assert.ok(review.approval, 'The synthetic revision must be reviewable');
  const revision = await owner(path + '/revisions', {
    requestId: randomUUID(),
    expectedDraftVersion: review.reference.draftVersion,
    expectedDesignVersion: review.reference.version,
    approval: review.approval,
  });
  const approved = await owner(path + '/revisions/' + revision.id + '/recipient');
  return { revision, approved };
}

async function annotations(bytes) {
  const load = getDocument({ data: Uint8Array.from(bytes), verbosity: 0 });
  try {
    const pdf = await load.promise;
    const links = [];
    const text = [];
    for (let number = 1; number <= pdf.numPages; number++) {
      const page = await pdf.getPage(number);
      for (const item of (await page.getTextContent()).items) {
        if ('str' in item) text.push(item.str);
      }
      for (const { subtype, url, rect } of await page.getAnnotations()) {
        if (subtype === 'Link') links.push({ number, url, rect });
      }
    }
    return { pages: pdf.numPages, links, text: text.join(' ') };
  } finally {
    await load.destroy();
  }
}

test('serves the approved revision and staged PDF through the real hosted viewer', async () => {
  const origin = new URL(process.env.DELIVERY_ORIGIN);
  assert.equal(origin.hostname, 'localhost', 'The packaged host must be on loopback');
  origin.hostname = '127.0.0.1';
  const workspace = '/v1/workspaces/' + process.env.DELIVERY_WORKSPACE;
  const staging = process.env.DELIVERY_STAGE;
  const endpoint = workspace + '/distributions';
  const cookie = sessionCookies(await readFile('cookies', 'utf8'));
  assert.ok(cookie && process.env.DELIVERY_CSRF, 'The synthetic owner session is required');
  const request = (path, options) =>
    fetch(new URL(path, origin), { redirect: 'manual', ...options });
  const owner = async (path, body, method = body === undefined ? 'GET' : 'POST') => {
    const response = await request(path, {
      method,
      body: body === undefined ? undefined : JSON.stringify(body),
      headers: {
        Cookie: cookie,
        'X-CSRF-TOKEN': process.env.DELIVERY_CSRF,
        'Content-Type': 'application/json',
      },
    });
    assert.ok(response.ok, 'Owner delivery operation returned HTTP ' + response.status);
    if (response.status !== 204) return response.json();
  };
  const status = async (path, expected, headers) => {
    const response = await request(path, { headers });
    assert.equal(response.status, expected, 'Recipient delivery status');
    return response;
  };
  const { revision, approved } = await fixture(owner, workspace);
  const slots = approved.document.destinations.map(({ handle }) => handle);
  assert.equal(
    new Set(slots).size,
    2,
    'Repeated destinations must have independent placement handles',
  );
  assert.ok(approved.document.destinations.every((entry) => entry.destination === destination));
  assert.ok(!JSON.stringify(approved).includes(privateText));

  const issue = (settings) =>
    owner(endpoint, {
      requestId: randomUUID(),
      revision: revision.id,
      expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
      ...settings,
    });
  const clean = await issue({});
  const shared = await issue({
    allowPdfDownload: true,
    measurement: 'WebActivity',
    links: slots.map((slot) => ({ slot, mode: 'Unmeasured' })),
  });
  const plan = await owner(endpoint + '/' + shared.id + '/links');
  assert.equal(new Set(plan.map((entry) => entry.occurrence)).size, 2);
  assert.equal(new Set(plan.map((entry) => entry.redirectPath)).size, 2);
  const copied = await (await status(shared.sharePath, 200)).json();
  const redirectOrigins = copied.document.destinations.map((entry) => entry.destination);
  assert.ok(!JSON.stringify(copied).includes(privateText));
  assert.deepEqual(copied.document.root, approved.document.root);
  assert.deepEqual(await (await status(clean.sharePath, 200)).json(), approved);

  async function stage(share) {
    const existing = new Set(await readdir(staging));
    const paths = await owner(endpoint + '/' + share.id + '/pdf', {});
    const directories = (await readdir(staging)).filter((entry) => !existing.has(entry));
    assert.equal(directories.length, 1, 'Exactly one new staged PDF is required');
    const artifact = await readFile(join(staging, directories[0], 'resume.pdf'));
    const delivered = Buffer.from(await (await status(paths.viewerPath, 200)).arrayBuffer());
    assert.ok(
      delivered.equals(artifact),
      'Hosted PDF bytes must match the approved staged artifact',
    );
    return { ...paths, artifact };
  }
  const cleanPdf = await stage(clean);
  const sharedPdf = await stage(shared);
  const cleanAnnotations = await annotations(cleanPdf.artifact);
  const sharedAnnotations = await annotations(sharedPdf.artifact);
  assert.ok(sharedAnnotations.pages > 1, 'The fixture must flow across multiple pages');
  assert.equal(cleanAnnotations.pages, sharedAnnotations.pages);
  for (const output of [cleanAnnotations, sharedAnnotations]) {
    assert.ok(output.text.includes(revisionText), 'The staged PDF is missing approved wording');
    assert.ok(!output.text.includes(privateText), 'The staged PDF exposed a private field');
  }
  assert.equal(cleanAnnotations.links.length, 2);
  assert.ok(cleanAnnotations.links.every(({ url }) => url === destination));
  assert.equal(sharedAnnotations.links.length, 2);
  assert.ok(
    redirectOrigins.every((url) => sharedAnnotations.links.some((entry) => entry.url === url)),
  );
  const areas = (links) => links.map(({ number, rect }) => ({ number, rect }));
  assert.deepEqual(areas(cleanAnnotations.links), areas(sharedAnnotations.links));
  await status(cleanPdf.viewerPath.replace(/file$/, 'download'), 404);
  await status(endpoint + '/' + shared.id + '/pdf', 401);
  const initial = await status(sharedPdf.viewerPath, 206, { Range: 'bytes=0-4' });
  assert.equal(initial.headers.get('Content-Range'), 'bytes 0-4/' + sharedPdf.artifact.length);
  assert.equal(initial.headers.get('Content-Disposition'), null);
  assert.match(initial.headers.get('Cache-Control'), /no-store/);
  assert.equal(await initial.text(), '%PDF-');
  await status(sharedPdf.viewerPath, 416, { Range: 'bytes=' + sharedPdf.artifact.length + '-' });

  await owner(endpoint + '/' + shared.id + '/measurement', undefined, 'DELETE');
  const followed = await status(plan[0].redirectPath, 302);
  assert.equal(followed.headers.get('Location'), destination);
  await owner(endpoint + '/' + shared.id + '/links/' + plan[0].occurrence, undefined, 'DELETE');
  await status(plan[0].redirectPath, 404);
  await status(plan[1].redirectPath, 302);

  const browser = await launchPrintBrowser();
  try {
    const page = await browser.newPage({ serviceWorkers: 'block' });
    page.setDefaultTimeout(15_000);
    const viewer = sharedPdf.viewerPath.replace(/\/file$/, '');
    const assets = new URL('./dist/recipient/browser/', import.meta.url);
    const unexpectedOrigins = [];
    await page.route('**/*', (route) => {
      const url = new URL(route.request().url());
      if (url.origin !== origin.origin) {
        unexpectedOrigins.push(url.origin);
        return route.abort();
      }
      if (url.pathname === shared.sharePath || url.pathname === viewer)
        return route.fulfill({ path: new URL('index.html', assets).pathname });
      if (
        /^\/(?:media\/|pdfjs\/(?:wasm\/)?)?[a-zA-Z0-9_.-]+\.(?:js|mjs|css|woff2|wasm|svg|ico)$/.test(
          url.pathname,
        )
      )
        return route.fulfill({ path: new URL(url.pathname.slice(1), assets).pathname });
      return route.continue();
    });
    await page.goto(new URL(shared.sharePath, origin).href);
    await page.getByText(revisionText, { exact: true }).first().waitFor();
    assert.equal(await page.getByText(privateText, { exact: true }).count(), 0);
    await page.goto(new URL(viewer, origin).href);
    await page.getByText('Page 1 of ' + sharedAnnotations.pages, { exact: true }).waitFor();
    assert.match(
      await page.getByRole('region', { name: 'Page 1 text' }).textContent(),
      /Approved delivery fixture/,
    );
    const [download] = await Promise.all([
      page.waitForEvent('download'),
      page.getByRole('link', { name: 'Download PDF' }).click(),
    ]);
    assert.equal(download.suggestedFilename(), 'resume.pdf');
    assert.ok(
      (await readFile(await download.path())).equals(sharedPdf.artifact),
      'The viewer download must match the exact staged bytes',
    );
    await page.getByRole('button', { name: 'Next page' }).press('Enter');
    await page.getByText('Page 2 of ' + sharedAnnotations.pages, { exact: true }).waitFor();

    await owner(endpoint + '/' + shared.id, undefined, 'DELETE');
    const revoked = await status(sharedPdf.viewerPath, 404, { Range: 'bytes=0-4' });
    assert.equal(revoked.headers.get('Content-Range'), null);
    await status(sharedPdf.downloadPath, 404);
    await status(shared.sharePath, 404);
    await status(plan[1].redirectPath, 404);
    await page.getByRole('button', { name: 'Previous page' }).press('Enter');
    await page.getByText('This PDF share is unavailable.').waitFor();
    assert.equal(await page.locator('canvas').isVisible(), false);
    assert.equal(await page.getByRole('link', { name: 'Download PDF' }).count(), 0);
    assert.ok(
      Buffer.from(await (await status(cleanPdf.viewerPath, 200)).arrayBuffer()).equals(
        cleanPdf.artifact,
      ),
    );
    assert.deepEqual(unexpectedOrigins, []);
  } finally {
    await browser.close();
  }
});
