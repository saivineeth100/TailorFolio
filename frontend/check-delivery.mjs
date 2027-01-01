import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { readFile, readdir } from 'node:fs/promises';
import { join } from 'node:path';
import { test } from 'node:test';
import { getDocument } from 'pdfjs-dist/legacy/build/pdf.mjs';
import {
  openPage,
  packagedOrigin,
  openTrackedRevision,
  trackingTitle,
  loadReport,
  waitForPrint,
} from './delivery-browser.mjs';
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

async function fixture(owner, workspace, title) {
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
    title,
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

test('builds a profile and custom resume, prints a revision and withdraws its link in the UI', async () => {
  const browser = await launchPrintBrowser();
  try {
    const origin = packagedOrigin();
    const unexpectedOrigins = [];
    const page = await openPage(browser, origin, unexpectedOrigins);
    const guest = await openPage(browser, origin, unexpectedOrigins);
    const button = (name) => page.getByRole('button', { name, exact: true });
    const click = (name) => button(name).click();
    const field = (name) => page.getByLabel(name, { exact: true });
    const mobile = { width: 360, height: 800 };
    const title = 'Product engineer';
    const summary = 'I design accessible maps.';
    const revised = 'I build route planners for cyclists.';
    const note = 'Private profile note';
    const originalName = 'Private first copy';
    const renamed = 'Private interview copy';
    const project = 'Maple Atlas';
    const detail = 'Mapped local cycle paths.';
    const overflow = () => page.evaluate(() => document.documentElement.scrollWidth > innerWidth);
    await page.setViewportSize(mobile);
    for (const path of ['/admin/', '/admin/users/']) {
      const check = guest.waitForResponse(
        (response) => new URL(response.url()).pathname === '/v1/access/admin',
      );
      await guest.goto(new URL(path, origin).href);
      assert.equal((await check).status(), 401);
      await guest.getByRole('heading', { name: 'Sign in' }).waitFor();
    }
    await page.goto(origin.href);
    await page.getByText('No resume has been published.', { exact: true }).waitFor();
    assert.equal(await page.locator('tf-document-preview').count(), 0);
    await page.getByRole('link', { name: 'My resumes' }).click();
    await button('Sign in').waitFor();
    await page.goBack();
    await page.getByRole('link', { name: 'My resumes' }).click();
    await field('Email').fill('demo@user.com');
    await field('Password').fill('Demo@123456');
    await click('Sign in');
    await click('Master profile');
    await field('Display name').fill('Jordan Park');
    await field('Summary').fill(summary);
    await field('Private note').fill(note);
    for (const name of ['Display name', 'Summary'])
      await field(name + ' visibility').selectOption({ label: 'Eligible' });
    await field('Profile section').selectOption('Project');
    await field('Project name').fill(project);
    await field('Overview').fill(detail);
    await field('Start date').fill('2024');
    await field('End date').fill('2021');
    await page.getByText('End date cannot be before start date.').waitFor();
    await page.getByRole('textbox', { name: /^End date/ }).fill('2025');
    for (const name of ['Project name', 'Overview'])
      await field(name + ' visibility').selectOption({ label: 'Eligible' });
    await click('Save profile');
    await page.getByText('Saved', { exact: true }).waitFor();
    await page.reload();
    await click('Create a resume');
    await field('Target role').fill(title);
    await page.getByText('2 of 2 profile entries selected.').waitFor();
    assert.equal(await page.getByText(note).count(), 0);
    await click('Create draft');
    await click('Edit fields');
    await button(summary + ' / Inspect Summary').click();
    await field('Only in this resume').fill(revised);
    await click('Apply wording');
    await click('Undo');
    await button(summary + ' / Inspect Summary').waitFor();
    await click('Redo');
    await click('Save this resume');
    await page.getByText('Saved.', { exact: true }).waitFor();
    await click('Back to design');
    await click('Components');
    await page.getByRole('combobox', { name: 'Record type' }).selectOption({ label: 'Project' });
    await click('New component');
    await field('Component name').fill('Project brief');
    await click('Heading');
    await click('Elements');
    await click('Text');
    await page
      .locator('.builder select:has(option[value="overview"])')
      .selectOption({ label: 'Overview' });
    assert.equal(await overflow(), false);
    for (const width of [1025, 1440, 1920]) {
      await page.setViewportSize({ width, height: 900 });
      assert.equal(await overflow(), false);
      const lines = await button('Back to resume')
        .locator('span')
        .evaluate((label) => {
          const range = document.createRange();
          range.selectNodeContents(label);
          return range.getClientRects().length;
        });
      assert.equal(lines, 1, 'The builder back label should fit on one line');
      assert.ok(await page.locator('.builder .stage').isVisible());
    }
    await click('Save component');
    await field('Apply Project brief to').selectOption({ index: 1 });
    await click('Save design to resume');
    await page.getByText('Design saved to this resume.').waitFor();
    await page.reload();
    await click(title);
    await page.setViewportSize(mobile);
    await click('Live view');
    await click('Print preview');
    const printed = async (preview) => {
      await waitForPrint(page, preview);
      const output = await annotations(await page.pdf({ preferCSSPageSize: true }));
      assert.equal(output.pages, 1);
      for (const text of [revised, project, detail])
        assert.ok(output.text.includes(text), 'Missing resume content');
      for (const text of [
        note,
        summary,
        'One-page goal',
        'Review and sharing',
        'Sign out',
        'Print resume',
        'Revision history',
        originalName,
        renamed,
      ])
        assert.ok(!output.text.includes(text), 'Unexpected content in printed resume');
    };
    await printed('Design preview');
    await page.setViewportSize({ width: 1280, height: 900 });
    await click('Review and sharing');
    await page.setViewportSize(mobile);
    await click('View print preview');
    assert.ok(await page.locator('.review-preview:focus').isVisible());
    await click('Back to review');
    assert.ok(await page.locator('#review-heading:focus').isVisible());
    await page.setViewportSize({ width: 1440, height: 900 });
    await field('Revision name (optional)').fill(originalName);
    await click('Approve and save revision');
    await button('Manage sharing').waitFor();
    const history = page.locator('.history');
    await history.getByText(originalName, { exact: true }).waitFor();
    await click('Rename revision 1');
    await field('Private name for revision 1').fill(renamed);
    await click('Save name');
    await history.getByText(renamed, { exact: true }).waitFor();
    await printed('Reviewed paper preview');
    await click('Manage sharing');
    await click('Prepare clean PDF');
    await page.getByText('Preparing clean PDF...', { exact: true }).waitFor();
    assert.equal(await button('Retry preparing PDF').count(), 0);
    const cleanDownload = page.getByRole('link', { name: 'Download clean PDF' });
    await cleanDownload.waitFor({ timeout: 95_000 });
    const [download] = await Promise.all([page.waitForEvent('download'), cleanDownload.click()]);
    const clean = await annotations(await readFile(await download.path()));
    assert.equal(clean.pages, 1);
    assert.ok(clean.text.includes(revised) && clean.text.includes(detail));
    assert.ok(!clean.text.includes(note));
    assert.ok(!clean.text.includes(renamed));
    await click('Create web link');
    const link = await page.getByRole('link', { name: 'Open web link' }).getAttribute('href');
    assert.ok(/^\/r\/[a-f0-9]{64}$/.test(link));
    await guest.setViewportSize(mobile);
    await guest.goto(new URL(link, origin).href);
    await guest.getByText(revised, { exact: true }).waitFor();
    assert.equal(await guest.getByText(renamed).count(), 0);
    assert.equal(await guest.getByText(note).count(), 0);
    assert.equal(await guest.locator('app-editor, app-access').count(), 0);
    await click('More');
    await click('Withdraw link');
    await click('Confirm withdrawal');
    await page.getByText('Web link withdrawn.', { exact: true }).waitFor();
    await guest.reload();
    await guest.getByText('This share is unavailable.').waitFor();
    assert.equal(await guest.getByText(revised).count(), 0);
    await click('Close dialog');
    await click('My resumes');
    await click('Copy a draft');
    await field('New resume title').fill('Second role');
    await click('Create copy');
    await click('Edit fields');
    await click(revised + ' / Inspect Summary');
    await field('Only in this resume').fill('I map walking routes.');
    await click('Apply wording');
    await click('Save this resume');
    await page.getByText('Saved.', { exact: true }).waitFor();
    await page.reload();
    await click('Second role');
    await click('Edit fields');
    await button('I map walking routes. / Inspect Summary').waitFor();
    await click('My resumes');
    await click(title);
    await click('Edit fields');
    await button(revised + ' / Inspect Summary').waitFor();
    await click('My resumes');
    await click('Master profile');
    assert.equal(await field('Summary').inputValue(), summary);
    await click('My resumes');
    await page.setViewportSize(mobile);
    // A manual resume must not inherit the previously selected master profile.
    for (const [mode, name, text] of [
      ['Write from scratch', 'Writing sample', 'I drew thirty trail maps.'],
      ['General resume', 'General portfolio', 'Specializing in navigation.'],
    ]) {
      await click('Create a resume');
      await page.getByText(mode, { exact: true }).click();
      await field('Resume title').fill(name);
      const manual = mode === 'Write from scratch';
      await field(manual ? 'Text block 1' : 'Resume-only text (optional)').fill(text);
      await click('Create draft');
      await click('Live view');
      await click('Print preview');
      await waitForPrint(page, 'Design preview');
      const paper = await annotations(await page.pdf({ preferCSSPageSize: true }));
      assert.ok(paper.text.includes(text));
      assert.equal(paper.text.includes(project), !manual);
      assert.equal(paper.text.includes(summary), !manual);
      assert.ok(!paper.text.includes(note));
      await click('My resumes');
    }
    await click('Sign out');
    await button('Sign in').waitFor();
    assert.equal(await page.locator('app-editor').count(), 0);
    assert.deepEqual(unexpectedOrigins, []);
  } finally {
    await browser.close();
  }
});

async function deliveryApi(origin) {
  const workspace = '/v1/workspaces/' + process.env.DELIVERY_WORKSPACE;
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
  return { owner, workspace, request };
}

test('serves the approved revision and staged PDF through the real hosted viewer', async () => {
  const origin = packagedOrigin();
  const { owner, workspace, request } = await deliveryApi(origin);
  const staging = process.env.DELIVERY_STAGE;
  const endpoint = workspace + '/distributions';
  const status = async (path, expected, headers) => {
    const response = await request(path, { headers });
    assert.equal(response.status, expected, 'Recipient delivery status');
    return response;
  };
  const { revision, approved } = await fixture(owner, workspace, 'Synthetic delivery draft');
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
    const unexpectedOrigins = [];
    const page = await openPage(browser, origin, unexpectedOrigins);
    const viewer = sharedPdf.viewerPath.replace(/\/file$/, '');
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
    // The UI offers whole days. Issue a short-lived copy through the same API to exercise real expiry.
    const expires = Date.now() + 5000;
    const temporary = await issue({
      expiresAt: new Date(expires).toISOString(),
      measurement: 'WebActivity',
    });
    await status(temporary.sharePath, 200);
    await new Promise((resolve) => setTimeout(resolve, Math.max(0, expires - Date.now())));
    await page.goto(new URL(temporary.sharePath, origin).href);
    await page.getByText('This share is unavailable.').waitFor();
    assert.equal(await page.getByRole('button', { name: 'Allow measurement' }).count(), 0);
    await status(
      '/v1/public/shares/' + temporary.sharePath.slice('/r/'.length) + '/measurement',
      404,
    );
    assert.deepEqual(unexpectedOrigins, []);
  } finally {
    await browser.close();
  }
});

test('tracks a consenting visit, direct link and hosted PDF before the worker runs', async () => {
  const origin = packagedOrigin();
  const { owner, workspace } = await deliveryApi(origin);
  await fixture(owner, workspace, trackingTitle);
  const browser = await launchPrintBrowser();
  try {
    const unexpected = [];
    const page = await openPage(browser, origin, unexpected);
    const guest = await openPage(browser, origin, unexpected);
    await page.setViewportSize({ width: 1440, height: 900 });
    await guest.setViewportSize({ width: 390, height: 844 });
    await openTrackedRevision(page, origin);
    const button = (name) => page.getByRole('button', { name, exact: true });
    const checkbox = (name) => page.getByRole('checkbox', { name });
    await page.getByText('Measurement and destinations', { exact: true }).click();
    assert.ok(await checkbox('PDF download requests').isDisabled());
    await checkbox('Allow recipient PDF downloads').check();
    for (const name of [
      'Web page activity',
      'Hosted PDF activity',
      'PDF download requests',
      'Direct links opened',
    ]) {
      assert.equal(await checkbox(name).isChecked(), false);
      await checkbox(name).check();
    }
    await button('Create web link').click();
    const web = await page.getByRole('link', { name: 'Open web link' }).getAttribute('href');
    await button('More').click();
    await button('Delivery settings').click();
    await page.getByText('Measurement requested', { exact: true }).waitFor();
    await button('Prepare hosted PDF').click();
    const viewer = await page
      .getByRole('link', { name: 'Open hosted PDF' })
      .getAttribute('href', { timeout: 95_000 });

    const accept = guest.getByRole('button', { name: 'Allow measurement' });
    const signal = async (path) => {
      const response = await guest.waitForResponse((r) => r.url().endsWith('/measurement/' + path));
      assert.equal(response.status(), path === 'pixel' ? 200 : 204, path);
      return response;
    };
    await guest.goto(new URL(web, origin).href);
    await guest.getByRole('button', { name: 'Continue without measurement' }).click();
    await guest.getByText('Activity measurement is off for this visit.').waitFor();
    const empty = await loadReport(page, 'View engagement report');
    await empty.getByText(/No eligible activity/).waitFor();
    await guest.reload();
    await Promise.all([signal('page-visible'), signal('pixel'), accept.click()]);
    // Keep the approved external destination local while the browser posts the real click.
    await guest.route(destination, (route) => route.fulfill({ status: 204 }));
    const [click] = await Promise.all([
      signal('link-request'),
      guest.locator('a[data-resume-link]').first().click(),
    ]);
    const duplicate = await guest.request.post(click.url(), {
      data: click.request().postDataJSON(),
    });
    assert.equal(duplicate.status(), 204);

    await guest.goto(new URL(viewer, origin).href);
    await Promise.all([signal('viewer-request'), signal('page-visible'), accept.click()]);
    await Promise.all([
      signal('page-visible'),
      guest.getByRole('button', { name: 'Next page' }).click(),
    ]);
    await guest.getByRole('button', { name: 'Previous page' }).click();
    await guest.getByText(/^Page 1 of /).waitFor();
    const [download] = await Promise.all([
      guest.waitForEvent('download'),
      guest.getByRole('button', { name: 'Download PDF' }).click(),
    ]);
    assert.equal(await download.failure(), null);
    const pending = await loadReport(page);
    await pending.getByText('2 observations awaiting classification.').waitFor();
    assert.deepEqual(unexpected, []);
  } finally {
    await browser.close();
  }
});
