import assert from 'node:assert/strict';
import { test } from 'node:test';
import packagedChromium from '@sparticuz/chromium';
import { chromium } from 'playwright-core';
import { layouts as starters } from './output-corpus.mjs';

test('Design Studio tries, cancels, applies, and reopens a layout across phone and desktop', async () => {
  const browser = await chromium.launch({
    executablePath: await packagedChromium.executablePath(),
  });
  try {
    const id = '08360b71-32f6-4eb1-9f85-a95813a46fbb';
    const theme = {
      id: 'd95f6751-0e75-4dfd-9aab-e0053e5f51ee',
      version: 1,
      name: 'Company colors',
      tokens: { Accent: { $type: 'color', hex: '#164E70' } },
    };
    const element = (handle, role, properties = {}) => ({
      handle,
      role,
      style: {},
      children: [],
      ...properties,
    });
    let longPreview = false;
    let deepSection = false;
    const singleColumn = (hex = '#244A82') => ({
      root: element('heading', 'Heading', {
        level: 2,
        text: 'Selected content',
        style: { HeadingColor: { $type: 'color', hex } },
      }),
      page: {},
      destinations: [],
    });
    const example = (text, hex = '#244A82') => ({
      root: element('document', 'Document', {
        children: [
          element('heading', 'Heading', {
            level: 1,
            text,
            style: { HeadingColor: { $type: 'color', hex } },
          }),
          ...(longPreview ? [element('intro', 'Text', { text: 'Introduction\n'.repeat(14) })] : []),
          ...(deepSection
            ? [element('summary', 'Text', { text: 'Summary line\n'.repeat(70) })]
            : []),
          element('columns', 'Columns', {
            children: [
              element('main', 'Column', {
                weight: 2,
                children: [
                  element('job-section', 'Section', {
                    children: [element('work', 'Text', { text: 'Operations Analyst' })],
                  }),
                  ...(longPreview
                    ? [element('project', 'Text', { text: 'Project details\n'.repeat(41) })]
                    : []),
                ],
              }),
              element('side', 'Sidebar', {
                weight: 1,
                children: [element('skills', 'Text', { text: 'Process mapping' })],
              }),
            ],
          }),
        ],
      }),
      page: {},
      destinations: [],
    });
    const layout = {
      id: 'editor-fixture-sidebar',
      version: 1,
      name: 'Fixture sidebar',
      saved: false,
      hasSuggestedTheme: false,
      sample: example('Sample document'),
    };
    const layoutKey = { id: layout.id, version: layout.version };
    const alternative = { ...layout, id: 'alternate', name: 'Alternate layout', sample: null };
    let layoutRequests = 0;
    const resumes = '/v1/workspaces/w/resumes';
    const studio = '/v1/workspaces/w/design-studio';
    const revisions = resumes + '/' + id + '/revisions';
    const revisionId = 'd7165180-32f6-4eb1-9f85-a95813a46fbb';
    let frozen;
    let publicationCount = 0;
    const draft = { id, version: 1, title: 'Studio check', created: '2026-12-26T00:00:00Z' };
    const samples = [
      draft,
      { ...draft, id: '666c80ef-b31b-4a84-abcd-0c7c06b3681d', title: 'Second sample' },
    ];
    let samplesAdded = false;
    let design = {
      schema: 1,
      root: 'document',
      nodes: [
        {
          id: 'document',
          component: 'document',
          componentVersion: 1,
          children: [{ node: 'page', slot: 0 }],
        },
        {
          id: 'page',
          component: 'page-layout',
          componentVersion: 1,
          children: [{ node: 'body', slot: 1 }],
        },
        {
          id: 'body',
          component: 'stack',
          componentVersion: 1,
          children: [{ node: 'long-section', slot: 5 }],
        },
        {
          id: 'long-section',
          component: 'section',
          componentVersion: 1,
          labelKey: 'project' + 'x'.repeat(70),
          children: [],
        },
      ],
      unplaced: [],
      theme: null,
    };
    const reference = { draft: id, draftVersion: 1, version: 0 };

    async function open(options, extraTemplates = []) {
      const needsSamples = !samplesAdded;
      const page = await browser.newPage(options);
      page.setDefaultTimeout(10000);
      const responses = new Map([
        ['/v1/auth/session', { userId: 'owner', roles: ['User', 'Admin'] }],
        ['/v1/auth/csrf', { token: 'fixture' }],
        ['/v1/workspaces/current', { id: 'w' }],
        ['/v1/workspaces/w/profile', { ownerId: 'owner', entries: [], next: null }],
        [
          studio + '/library',
          {
            themes: [theme],
            templates: [
              layout,
              alternative,
              {
                id: 'fb76f759-1977-43d4-86cd-ffa7229e4fc3',
                version: 1,
                name: 'Saved project template',
                saved: true,
                hasSuggestedTheme: true,
                sample: null,
              },
              ...extraTemplates,
            ],
            components: [
              {
                id: 'faa1b603-30ec-4a30-8ec7-67602908b40f',
                version: 1,
                archived: false,
                definition: {
                  schemaVersion: 1,
                  name: 'Read-only project summary',
                  recordKind: 'Project',
                  blocks: [{ id: 'text', version: 1, slots: { text: { field: 'overview' } } }],
                },
              },
            ],
            records: [],
            fonts: [],
          },
        ],
      ]);
      await page.route('**/*', (route) => {
        const request = route.request();
        const { pathname } = new URL(request.url());
        if (request.isNavigationRequest() || /^\/(?:media\/)?[\w.-]+$/.test(pathname)) {
          const asset = request.isNavigationRequest() ? 'index.html' : pathname.slice(1);
          return route.fulfill({ path: 'dist/editor/browser/' + asset });
        }
        if (pathname === '/v1/access/editor') return route.fulfill({ status: 204 });
        if (pathname === resumes)
          return route.fulfill({ json: { drafts: samplesAdded ? samples : [], next: null } });
        if (pathname === resumes + '/sample') {
          assert.equal(request.method(), 'POST');
          assert.equal(request.headers()['x-csrf-token'], 'fixture');
          assert.equal(samplesAdded, false);
          samplesAdded = true;
          return route.fulfill({ json: { drafts: samples, next: null } });
        }
        if (pathname === resumes + '/' + id)
          return route.fulfill({
            json: { draft, fields: [], preferences: { pinned: [], preferred: [], excluded: [] } },
          });
        if (pathname === revisions && request.method() === 'GET')
          return route.fulfill({ json: frozen ? [frozen] : [] });
        if (pathname === revisions) {
          frozen = {
            id: revisionId,
            draft: id,
            draftVersion: draft.version,
            designVersion: reference.version,
            number: 1,
            created: draft.created,
          };
          return route.fulfill({ json: frozen });
        }
        if (pathname === revisions + '/homepage')
          return route.fulfill({ json: { publicationId: null, revisionId: null } });
        if (pathname === revisions + '/' + revisionId + '/homepage') {
          publicationCount++;
          return route.fulfill({
            json: { publicationId: '650c63c4-e0f3-46c2-893e-cbcfe374353b', revisionId },
          });
        }
        if (pathname === revisions + '/' + revisionId + '/recipient')
          return route.fulfill({
            json: { formatVersion: 1, document: singleColumn() },
          });
        if (pathname === '/v1/workspaces/w/distributions') return route.fulfill({ json: [] });
        if (pathname === revisions + '/review') {
          const document = design.template ? example('Education included') : singleColumn();
          return route.fulfill({
            json: {
              reference,
              recipient: { formatVersion: 1, document },
              approval: 'A'.repeat(64),
              error: null,
              diagnostics: [],
            },
          });
        }
        if (pathname === studio + '/drafts/' + id)
          return route.fulfill({ json: { reference, design, items: [] } });
        if (pathname === studio + '/drafts/' + id + '/layout') {
          const body = request.postDataJSON();
          assert.equal(body.expectedVersion, draft.version);
          assert.equal(body.applyTheme, false);
          assert.deepEqual(
            body.template,
            body.template.id === alternative.id ? { id: alternative.id, version: 1 } : layoutKey,
          );
          assert.deepEqual(body.design.theme, { id: theme.id, version: theme.version });
          assert.equal(body.design.template, undefined);
          layoutRequests++;
          return route.fulfill({
            json: {
              design: {
                ...body.design,
                nodes: [
                  ...body.design.nodes,
                  { id: 'education', component: 'section', componentVersion: 1, children: [] },
                ],
                template: body.template,
                unplaced: ['education'],
              },
              review: [
                { node: 'education', reason: 'NeedsPlacement' },
                { node: 'document', reason: 'PageStyleChanged' },
              ],
            },
          });
        }
        if (pathname === studio + '/drafts/' + id + '/preview') {
          const body = request.postDataJSON();
          assert.equal(body.expectedVersion, draft.version);
          const includesEducation = body.design.nodes
            .find((node) => node.id === 'body')
            .children.some((child) => child.node === 'education');
          const hex = body.design.theme?.id === theme.id ? theme.tokens.Accent.hex : '#244A82';
          return route.fulfill({
            json: {
              owner: body.design.template
                ? example(includesEducation ? 'Education included' : 'Selected content', hex)
                : singleColumn(hex),
              ownerReferences: deepSection
                ? [
                    {
                      handle: 'heading',
                      node: { draft: { workspace: 'w', value: id }, value: 'long-section' },
                    },
                    {
                      handle: 'job-section',
                      node: { draft: { workspace: 'w', value: id }, value: 'education' },
                    },
                  ]
                : [],
              diagnostics: [],
            },
          });
        }
        if (pathname === resumes + '/' + id + '/design') {
          const body = request.postDataJSON();
          assert.equal(body.expectedVersion, draft.version);
          assert.deepEqual(body.design.theme, { id: theme.id, version: theme.version });
          if (body.design.template) {
            assert.deepEqual(body.design.template, layoutKey);
            assert.deepEqual(body.design.unplaced, []);
          }
          design = body.design;
          draft.version++;
          reference.draftVersion++;
          reference.version++;
          return route.fulfill({ json: reference });
        }
        return responses.has(pathname)
          ? route.fulfill({ json: responses.get(pathname) })
          : route.abort();
      });
      await page.goto('http://localhost/admin/editor/');
      if (needsSamples) await page.getByRole('button', { name: 'Add sample resumes' }).click();
      await page.getByRole('button', { name: /Studio check/ }).click();
      await page.getByRole('button', { name: 'Design', exact: true }).click();
      await page
        .locator('app-draft-design')
        .getByText(design.template ? 'Education included' : 'Selected content', { exact: true })
        .waitFor({ state: 'attached' });
      return page;
    }

    const phone = await open({
      viewport: { width: 360, height: 800 },
      isMobile: true,
      hasTouch: true,
    });
    const layoutsButton = (page) => page.getByRole('button', { name: 'Layouts', exact: true });
    await phone.getByRole('heading', { name: 'Arrange sections' }).waitFor();
    await layoutsButton(phone).tap();
    const gallery = await phone.locator('.layout-cards').boundingBox();
    assert.ok(gallery && gallery.y + gallery.height < 800);
    await phone.getByRole('button', { name: 'Themes', exact: true }).tap();
    await phone.getByLabel('Choose a theme').selectOption(theme.id);
    await phone.getByRole('button', { name: 'Apply to this resume' }).tap();
    await phone.getByRole('button', { name: 'Content', exact: true }).tap();
    await phone.getByText('Unsaved design changes. Open Design to save or undo them.').waitFor();
    await phone.getByRole('button', { name: 'Design', exact: true }).tap();
    await phone.getByRole('heading', { name: 'Company themes' }).waitFor();
    const showPreview = phone.getByRole('button', { name: 'Live view', exact: true });
    assert.equal(await phone.getByRole('heading', { name: 'Selected content' }).count(), 0);
    await showPreview.tap();
    await phone.getByText('Provisional preview of the unsaved design.').waitFor();
    assert.equal(
      await phone
        .getByRole('heading', { name: 'Selected content' })
        .evaluate((node) => getComputedStyle(node).color),
      'rgb(22, 78, 112)',
    );
    assert.ok(await phone.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    await phone.getByRole('button', { name: 'Back to design tools' }).tap();
    await phone.getByRole('heading', { name: 'Company themes' }).waitFor();
    await phone.getByRole('button', { name: 'Save design to resume' }).tap();
    await phone.getByText('Design saved to this resume.', { exact: true }).waitFor();

    const reviewTab = phone.getByRole('button', { name: 'Review and sharing' });
    const reviewed = phone.getByRole('region', { name: 'Reviewed paper preview' });
    await reviewTab.tap();
    await phone.getByRole('button', { name: 'Review saved draft' }).tap();
    await reviewed.getByRole('heading', { name: 'Selected content' }).waitFor();
    await phone.getByRole('button', { name: 'Approve and save revision' }).tap();
    await phone.getByRole('button', { name: 'Set as default resume' }).tap();
    await phone.getByRole('button', { name: 'Publish revision 1' }).tap();
    await phone.getByText('Revision 1 is now public on the homepage.').waitFor();
    await phone.getByRole('button', { name: 'Design', exact: true }).tap();

    // Check trial controls against the full gallery and the sticky editor header.
    const wide = await open(
      { viewport: { width: 1280, height: 850 } },
      starters.map(({ id, name, version }) => ({ ...layout, id, name, version, sample: null })),
    );
    await layoutsButton(wide).click();
    await wide.getByRole('button', { name: /^Fixture sidebar/ }).click();
    await wide
      .getByRole('region', { name: layout.name })
      .getByText('1 page', { exact: true })
      .waitFor();
    const controls = wide.locator('.trial-controls');
    assert.equal(await controls.locator('.compare button').count(), starters.length + 2);
    await wide.evaluate(() => window.scrollTo(0, document.body.scrollHeight));
    const header = await wide.locator('header.toolbar:visible').first().boundingBox();
    const panel = await controls.boundingBox();
    const paper = await wide.locator('.trial-preview tf-document-preview').boundingBox();
    assert.ok(panel.y >= header.y + header.height && panel.x + panel.width <= paper.x);
    await wide.close();

    const control = (name) => phone.getByRole('button', { name, exact: true });
    await control('Layout').tap();
    const card = phone.getByRole('button', { name: /^Fixture sidebar/ });
    const sample = phone.locator('.layout-thumbnail').getByText('Sample document', { exact: true });
    await sample.waitFor({ state: 'visible' });
    assert.equal(await sample.count(), 1);
    const saved = phone.getByRole('button', { name: /Saved project template/ });
    await saved.tap();
    await phone.getByLabel("Try the template's theme").waitFor();
    const trial = phone.getByRole('region', { name: layout.name });
    const apply = control('Apply layout');
    await card.press('Enter');
    await trial.getByText('1 page', { exact: true }).waitFor();
    await trial.getByRole('heading', { name: 'Needs placement' }).waitFor();
    await trial.getByText('This layout changes custom page settings.').waitFor();
    assert.equal(await control('Save design to resume').isVisible(), false);
    assert.ok(await phone.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    await trial.locator('.unplaced select').selectOption('body');
    await trial.getByRole('heading', { name: 'Arrange sections' }).waitFor();
    await control(alternative.name).tap();
    await phone
      .getByRole('region', { name: alternative.name })
      .locator('.unplaced select')
      .waitFor();
    await control(layout.name).tap();
    await trial.getByRole('heading', { name: 'Arrange sections' }).waitFor();
    assert.equal(await trial.getByLabel('Place Section', { exact: true }).inputValue(), 'body');
    await control('Cancel trial').tap();
    await phone.getByText('Layout trial canceled.', { exact: true }).waitFor();
    assert.equal(reference.version, 1);

    // The group fits a fresh page, but the first record should use the space below the intro.
    longPreview = true;
    await card.tap();
    await trial.getByText('2 pages', { exact: true }).waitFor();
    const first = trial.locator('.print-pages > .paper').first();
    assert.match(await first.innerText(), /Operations Analyst/);
    assert.doesNotMatch(await first.innerText(), /Process mapping/);
    longPreview = false;
    await apply.tap();
    await phone.getByText('Layout applied. Save the design to keep it.', { exact: true }).waitFor();
    await control('Undo design change').tap();
    await phone.getByText('Design change undone.', { exact: true }).waitFor();
    await phone.getByRole('heading', { name: 'Needs placement' }).waitFor({ state: 'hidden' });
    assert.equal(await card.getByText('Current layout').count(), 0);
    assert.equal(reference.version, 1);

    await layoutsButton(phone).tap();
    await card.tap();
    await trial.getByText('1 page', { exact: true }).waitFor();
    await apply.tap();
    await phone.getByText('Layout applied. Save the design to keep it.', { exact: true }).waitFor();
    const placement = phone.getByRole('region', { name: 'Section placement' });
    await placement.locator('.unplaced select').selectOption('body');
    await placement.getByRole('heading', { name: 'Arrange sections' }).waitFor();
    await showPreview.tap();
    await phone.getByRole('heading', { name: 'Education included' }).waitFor();
    await control('Back to design tools').tap();
    await control('Save design to resume').tap();
    await phone.getByText('Design saved to this resume.', { exact: true }).waitFor();
    assert.equal(layoutRequests, 5);
    assert.equal(reference.version, 2);
    await phone.getByRole('button', { name: 'Preview', exact: true }).tap();
    await phone.getByRole('heading', { name: 'Education included' }).waitFor();
    await reviewTab.tap();
    await reviewed.getByRole('heading', { name: 'Education included' }).waitFor();
    await reviewed.getByRole('heading', { name: 'Saved draft' }).waitFor();
    await reviewed.locator('.print-pages .columns').first().waitFor();
    await phone.getByRole('button', { name: 'Approve and save revision' }).waitFor();
    const publishedRevision = phone.getByRole('button', { name: /Revision 1.*Homepage default/ });
    assert.equal(await publishedRevision.getAttribute('aria-pressed'), 'false');
    assert.equal(publicationCount, 1);
    // Deliberately reopening the published snapshot must still show the old layout.
    await publishedRevision.tap();
    await reviewed.getByRole('heading', { name: 'Selected content' }).waitFor();
    assert.equal(await publishedRevision.getAttribute('aria-pressed'), 'true');
    assert.equal(await reviewed.locator('.columns').count(), 0);
    const reopenedPhone = await open(
      { viewport: { width: 320, height: 800 }, isMobile: true, hasTouch: true },
      starters.map(({ id, name, version }) => ({ ...layout, id, name, version })),
    );
    await reopenedPhone.getByRole('button', { name: /^Projectx{70}/ }).waitFor();
    await layoutsButton(reopenedPhone).tap();
    await reopenedPhone.getByRole('button', { name: /Fixture sidebar.*Current layout/ }).waitFor();
    await reopenedPhone.getByRole('button', { name: /Saved project template/ }).tap();
    const tryButton = await reopenedPhone
      .getByRole('button', { name: 'Try Saved project template' })
      .boundingBox();
    assert.ok(tryButton && tryButton.y >= 0 && tryButton.y + tryButton.height <= 800);
    assert.ok(
      await reopenedPhone.evaluate(
        () => document.documentElement.scrollWidth <= document.documentElement.clientWidth,
      ),
    );
    await reopenedPhone.close();

    deepSection = true;
    design.nodes.find((n) => n.id === 'page').children.push({ node: 'sidebar', slot: 1 });
    design.nodes.push({ id: 'sidebar', component: 'sidebar', componentVersion: 1, children: [] });
    const desktop = await open({ viewport: { width: 1200, height: 850 } });
    const structure = await desktop.locator('.tools').boundingBox();
    const canvas = await desktop.locator('#studio-preview-panel').boundingBox();
    assert.ok(
      structure &&
        canvas &&
        canvas.x + canvas.width <= structure.x &&
        Math.abs(structure.y - canvas.y) < 10,
    );
    const jumps = desktop.locator('.jump');
    await jumps.last().click();
    const work = desktop
      .locator('#studio-preview-panel')
      .getByText('Operations Analyst', { exact: true });
    await desktop.locator('section.highlighted').waitFor();
    const visible = await work.boundingBox();
    assert.ok(visible && visible.y > canvas.y && visible.y + visible.height <= 850);
    assert.equal(await desktop.evaluate(() => window.scrollY), 0);
    await work.hover();
    const floating = desktop.locator('.floating');
    assert.equal(await floating.evaluate((bar) => getComputedStyle(bar).opacity), '1');
    await floating.locator('select').selectOption('sidebar');
    await desktop
      .locator('h4')
      .filter({ hasText: 'Sidebar' })
      .getByText('1', { exact: true })
      .waitFor();
    await desktop.getByRole('button', { name: 'Undo design change' }).click();
    const emptyColumn = desktop.getByText('Drop a section here');
    await emptyColumn.waitFor();
    await work.hover();
    await floating.locator('.grip').dragTo(emptyColumn);
    await emptyColumn.waitFor({ state: 'hidden' });
    await desktop.getByRole('button', { name: 'Undo design change' }).click();
    await emptyColumn.waitFor();
    await desktop.locator('#studio-preview-panel').evaluate((pane) => (pane.scrollTop = 0));
    await desktop.getByRole('button', { name: 'Education included / Inspect Style' }).click();
    await desktop
      .locator('.jump[aria-pressed="true"]')
      .filter({ hasText: /Project/ })
      .waitFor();
    assert.equal(await jumps.first().getAttribute('aria-pressed'), 'true');
    const inspector = await desktop.locator('.properties').boundingBox();
    assert.ok(inspector && inspector.x + inspector.width <= canvas.x);
    await desktop.locator('.current .more').click();
    await desktop.locator('.current select').waitFor();
    await desktop.locator('.current .more').click();
    const original = await jumps.allTextContents();
    await jumps.first().dragTo(jumps.last());
    await desktop.locator('.jump').first().filter({ hasText: 'Section' }).waitFor();
    assert.deepEqual(await jumps.allTextContents(), original.reverse());
    await desktop.getByRole('button', { name: 'Undo design change' }).click();
    await jumps
      .first()
      .filter({ hasText: /Project/ })
      .waitFor();
    await jumps.last().dragTo(emptyColumn);
    await emptyColumn.waitFor({ state: 'hidden' });
    await desktop.locator('.current .more').click();
    assert.equal(await desktop.locator('.current select').inputValue(), 'sidebar');
    await desktop.getByRole('button', { name: 'Undo design change' }).click();
    await emptyColumn.waitFor();
    await desktop.getByRole('button', { name: 'Blocks', exact: true }).click();
    await desktop.getByLabel('Find a block').fill('Stack');
    assert.equal(await desktop.locator('.tree li').count(), 1);
    await desktop.getByRole('button', { name: 'Stack', exact: true }).click();
    const selected = desktop.getByRole('heading', { name: 'Properties for Stack' });
    await selected.and(desktop.locator(':focus')).waitFor();
    assert.ok((await desktop.locator('tf-studio .studio').boundingBox()).width > 900);
    const preview = await desktop.getByRole('region', { name: 'Design preview' }).boundingBox();
    assert.ok(preview.y >= 0 && preview.y + preview.height <= 850);
    await desktop.getByRole('button', { name: 'Themes', exact: true }).click();
    await desktop.getByText(/Applied to this resume.*Company colors/).waitFor();
    assert.equal(reference.version, 2);
    assert.equal(
      await desktop
        .getByRole('heading', { name: 'Education included' })
        .evaluate((node) => getComputedStyle(node).color),
      'rgb(22, 78, 112)',
    );
  } finally {
    await browser.close();
  }
});
