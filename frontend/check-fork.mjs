import assert from 'node:assert/strict';
import { test } from 'node:test';
import packagedChromium from '@sparticuz/chromium';
import { chromium } from 'playwright-core';

test('mobile fork previews the saved order and connects keyboard inspection to the exact field', async () => {
  const browser = await chromium.launch({
    executablePath: await packagedChromium.executablePath(),
  });
  try {
    const viewport = { width: 360, height: 800 };
    const page = await browser.newPage({ viewport, isMobile: true, hasTouch: true });
    await page.addInitScript(() => {
      Object.defineProperty(navigator, 'share', {
        value: ({ url }) => {
          window.syntheticShare = url;
          return Promise.resolve();
        },
      });
    });
    page.setDefaultTimeout(5000);
    const application = 'b230c9b2-a59b-4f77-a73c-4b4909989944';
    const draft = {
      application,
      id: '08360b71-32f6-4eb1-9f85-a95813a46fbb',
      version: 1,
      title: 'Test resume',
      created: '2026-12-26T00:00:00Z',
    };
    const first = '22fe7b95-77e2-4d95-93f7-fe5c8a4a1149';
    const second = '9a038b69-cd3f-41e0-b7a9-e3a67ba8af40';
    const collection = '/v1/workspaces/w/resumes';
    const resource = collection + '/' + draft.id;
    const studio = '/v1/workspaces/w/design-studio/drafts/' + draft.id;
    const original = (item, baseText) => ({
      target: {
        item: { draft: { workspace: 'w', value: draft.id }, value: item },
        key: { value: 'text' },
      },
      source: null,
      baseText,
      replacement: null,
      hidden: false,
      locked: false,
      sourceUnavailable: false,
      allowsWording: true,
      review: null,
    });
    const fields = new Map([
      [first, original(first, 'Opening text')],
      [second, original(second, 'Closing text')],
    ]);
    let order = [first, second];
    const revisions = resource + '/revisions';
    const distributions = '/v1/workspaces/w/distributions';
    const revisionId = '48887ab9-a490-449a-a940-29dd07eaac35';
    const webPath = '/r/' + 'a'.repeat(64);
    const viewerPath = '/viewer/' + 'a'.repeat(64);
    const portfolio = 'https://example.invalid/portfolio/' + 'long-destination'.repeat(7);
    const occurrence = '3feb26de-3eb3-4f37-84e8-e6d0abb2e324';
    const measurement = {
      requested: 'WebActivity',
      policyVersion: 1,
      collectionVersion: 1,
      status: 'Requested',
      disabledAt: null,
    };
    const deliveryLink = {
      occurrence,
      slot: 'portfolio',
      mode: 'Unmeasured',
      destination: portfolio,
      redirectPath: '/l/' + 'b'.repeat(64),
      disabled: false,
    };
    const exports = [];
    let frozen = null;
    let freezeRequest = null;
    let reviewedPaper = 0;
    let reviewedManual = [];
    const approvedDocument = () => ({
      formatVersion: 1,
      document: {
        root: {
          handle: 'root',
          role: 'Document',
          style: {},
          children: [
            {
              handle: 'page',
              role: 'Page',
              style: {},
              children: [
                {
                  handle: 'text',
                  role: 'Text',
                  text: 'Frozen recipient wording',
                  style: {},
                  children: [],
                },
                {
                  handle: 'portfolio',
                  role: 'Link',
                  link: 'portfolio',
                  text: 'Portfolio',
                  style: {},
                  children: [],
                },
              ],
            },
          ],
        },
        page: { Paper: { $type: 'paper', size: reviewedPaper } },
        destinations: [{ handle: 'portfolio', destination: portfolio }],
      },
    });
    const responses = new Map([
      ['/v1/auth/session', { userId: 'owner', roles: ['User'] }],
      ['/v1/auth/csrf', { token: 'fixture' }],
      ['/v1/workspaces/current', { id: 'w' }],
      ['/v1/workspaces/w/profile', { ownerId: 'owner', entries: [], next: null }],
      [
        '/v1/workspaces/w/context/jobs/' + application,
        {
          version: 1,
          value: {
            id: application,
            label: 'Platform',
            role: 'Engineer',
            date: '2026-12-20',
            company: null,
            description: null,
            excludedRecords: [],
          },
        },
      ],
      [
        '/v1/workspaces/w/design-studio/library',
        {
          templates: [],
          themes: [],
          records: [
            {
              kind: 'Project',
              component: 'project-record',
              componentVersion: 1,
              name: 'Project',
              variants: [],
              primitives: ['heading', 'text'].map((id) => ({
                id,
                version: 1,
                slots: [
                  { name: 'text', required: true, choices: [{ field: 'text', editable: true }] },
                ],
              })),
            },
          ],
          fonts: [],
          components: [],
        },
      ],
      ['/v1/workspaces/w/print-defaults', { paper: 'a4', orientation: 'portrait', version: 1 }],
    ]);
    await page.route('**/*', (route) => {
      const request = route.request();
      const { pathname } = new URL(request.url());
      if (request.isNavigationRequest() || /^\/(?:media\/)?[\w.-]+$/.test(pathname)) {
        const asset = request.isNavigationRequest() ? 'index.html' : pathname.slice(1);
        return route.fulfill({ path: 'dist/editor/browser/' + asset });
      }
      if (pathname === '/v1/access/editor') return route.fulfill({ status: 204 });
      if (pathname === collection) return route.fulfill({ json: { drafts: [draft], next: null } });
      if (pathname === resource)
        return route.fulfill({
          json: {
            draft,
            fields: order.map((item) => fields.get(item)),
            preferences: { pinned: [], preferred: [], excluded: [] },
          },
        });
      if (pathname.startsWith('/v1/workspaces/w/designs/') && pathname.endsWith('/versions')) {
        const { definition, expectedVersion } = request.postDataJSON();
        assert.equal(expectedVersion, 0);
        assert.equal(JSON.stringify(definition).includes('Revised opening'), false);
        assert.deepEqual(
          definition.blocks.map((block) => block.id),
          ['heading', 'text'],
        );
        const saved = { id: pathname.split('/').at(-2), version: 1, archived: false, definition };
        responses.get('/v1/workspaces/w/design-studio/library').components.push(saved);
        return route.fulfill({ json: saved });
      }
      if (pathname === studio)
        return route.fulfill({
          json: {
            reference: { draft: draft.id, draftVersion: draft.version, version: 1 },
            design: {
              schema: 1,
              root: 'root',
              unplaced: [],
              nodes: [
                {
                  id: 'root',
                  component: 'stack',
                  componentVersion: 1,
                  children: order.map((node) => ({ node, slot: 5 })),
                },
                ...order.map((item) => ({
                  id: item,
                  component: 'text',
                  componentVersion: 1,
                  item,
                  placement: item,
                  children: [],
                })),
              ],
            },
            items: order.map((id) => ({
              id,
              kind: id === first ? 'Project' : null,
              fields: ['text'],
            })),
          },
        });
      if (pathname === studio + '/preview') {
        assert.equal(request.postDataJSON().expectedVersion, draft.version);
        return route.fulfill({
          json: {
            owner: {
              root: {
                handle: 'root',
                role: 'Document',
                style: {},
                children: [
                  {
                    handle: 'columns',
                    role: 'Columns',
                    style: {},
                    children: order.map((item) => ({
                      handle: 'column-' + item,
                      role: 'Column',
                      style: {},
                      children: [
                        {
                          handle: 'article-' + item,
                          role: 'Article',
                          style: {},
                          children: [
                            {
                              handle: item,
                              role: 'Text',
                              text: fields.get(item).replacement ?? fields.get(item).baseText,
                              style: {},
                              children: [],
                            },
                          ],
                        },
                      ],
                    })),
                  },
                  ...Array.from({ length: 76 }, (_, index) => ({
                    handle: 'line-' + index,
                    role: 'Text',
                    text: 'Long resume entry ' + index,
                    style: {},
                    children: [],
                  })),
                ],
              },
              page: {},
              destinations: [],
            },
            ownerReferences: order.flatMap((item) => [
              {
                handle: 'article-' + item,
                node: { draft: fields.get(item).target.item.draft, value: item },
              },
              {
                handle: item,
                node: { draft: fields.get(item).target.item.draft, value: item },
                field: fields.get(item).target,
              },
            ]),
            diagnostics: [{ code: 'SLOT_UNPLACED' }],
          },
        });
      }
      if (pathname === resource + '/commands') {
        const body = request.postDataJSON();
        if (body.commands.length) {
          assert.equal(body.expectedVersion, 2);
          assert.deepEqual(body.commands, [
            { action: 'replace', item: first, key: 'text', text: 'Revised opening' },
          ]);
          fields.get(first).replacement = body.commands[0].text;
          draft.version++;
          return route.fulfill({ json: { id: draft.id, version: draft.version } });
        }
        assert.equal(body.expectedVersion, 1);
        assert.deepEqual(body.commands, []);
        assert.deepEqual(body.itemOrder, [second, first]);
        order = body.itemOrder;
        draft.version++;
        return route.fulfill({ json: { id: draft.id, version: draft.version } });
      }
      if (pathname === revisions + '/review') {
        const body = request.postDataJSON();
        reviewedPaper = body.paper;
        reviewedManual = body.approvedManual;
        return route.fulfill({
          json: {
            reference: { draft: draft.id, draftVersion: draft.version, version: 1 },
            recipient: approvedDocument(),
            approval: 'A'.repeat(64),
            error: null,
            diagnostics: reviewedManual.length
              ? []
              : [
                  {
                    code: 'RECIPIENT_APPROVAL_REQUIRED',
                    field: { item: { value: first }, key: { value: 'text' } },
                  },
                ],
          },
        });
      }
      if (pathname === revisions && request.method() === 'GET') {
        return route.fulfill({ json: frozen ? [frozen] : [] });
      }
      if (pathname === revisions) {
        const body = request.postDataJSON();
        assert.equal(body.paper, 1);
        assert.equal(body.expectedDraftVersion, 2);
        assert.deepEqual(body.approvedManual, [{ item: first, field: 'text' }]);
        if (!frozen) {
          freezeRequest = body;
          frozen = {
            id: revisionId,
            draft: draft.id,
            number: 1,
            draftVersion: 2,
            designVersion: 1,
            created: draft.created,
          };
          return route.abort();
        }
        assert.deepEqual(body, freezeRequest);
        return route.fulfill({ json: frozen });
      }
      if (pathname === revisions + '/' + revisionId + '/recipient')
        return route.fulfill({ json: approvedDocument() });
      if (pathname === '/v1/measurement-policy')
        return route.fulfill({ json: { available: true, automatic: false } });
      if (pathname === distributions && request.method() === 'GET')
        return route.fulfill({ json: exports });
      if (pathname === distributions) {
        const body = request.postDataJSON();
        assert.equal(body.revision, revisionId);
        assert.equal(body.allowPdfDownload, !body.privateExport);
        assert.equal(body.measurement, body.privateExport ? undefined : 'WebActivity');
        assert.deepEqual(
          body.links,
          body.privateExport ? undefined : [{ slot: 'portfolio', mode: 'Unmeasured' }],
        );
        const share = {
          id: body.requestId,
          revision: revisionId,
          sharePath: body.privateExport ? '' : webPath,
          expiresAt: body.expiresAt,
          revokedAt: null,
          pdfReady: false,
        };
        exports.push(share);
        return route.fulfill({ json: share });
      }
      const publishedCopy = exports.find((item) => item.sharePath);
      if (publishedCopy) {
        const delivery = distributions + '/' + publishedCopy.id;
        if (pathname === delivery + '/measurement') {
          if (request.method() === 'DELETE') {
            measurement.status = 'Disabled';
            measurement.collectionVersion++;
            measurement.disabledAt = new Date().toISOString();
          }
          return route.fulfill({ json: measurement });
        }
        if (pathname === delivery + '/links') return route.fulfill({ json: [deliveryLink] });
        if (pathname === delivery + '/links/' + occurrence && request.method() === 'DELETE') {
          deliveryLink.disabled = true;
          return route.fulfill({ status: 204 });
        }
      }
      if (pathname.startsWith(distributions + '/') && pathname.endsWith('/pdf')) {
        const share = exports.find((item) => pathname === distributions + '/' + item.id + '/pdf');
        share.pdfReady = true;
        return route.fulfill({
          json: {
            viewerPath: share.sharePath ? viewerPath + '/file' : '',
            downloadPath: share.sharePath ? viewerPath + '/download' : null,
          },
        });
      }
      return responses.has(pathname)
        ? route.fulfill({ json: responses.get(pathname) })
        : route.abort();
    });

    await page.goto('http://localhost/admin/editor/');
    const button = (name) => page.getByRole('button', { name, exact: true });
    const printSettings = button('Print settings');
    const paperSize = page.getByLabel('Paper size');
    await printSettings.press('Enter');
    await paperSize.waitFor();
    assert.equal(await printSettings.getAttribute('aria-expanded'), 'true');
    assert.equal(
      await printSettings.evaluate((element) => element === document.activeElement),
      true,
    );
    for (const width of [320, 390, 768, 1024, 1440]) {
      await page.setViewportSize({ width, height: viewport.height });
      assert.equal(
        await page.evaluate((limit) => document.documentElement.scrollWidth <= limit, width),
        true,
        `workspace shell fits ${width}px`,
      );
    }
    await page.setViewportSize(viewport);
    await printSettings.press('Enter');
    await paperSize.waitFor({ state: 'hidden' });
    const moveDown = page
      .locator('.content-list ol > li')
      .first()
      .getByRole('button', { name: 'Move down' });
    await page.getByRole('button', { name: /Test resume/ }).tap();
    const toolbar = page.locator('app-fork-editor > .toolbar');
    for (const width of [320, 390, 1024, 1430]) {
      await page.setViewportSize({ width, height: viewport.height });
      assert.ok((await toolbar.boundingBox()).height < (width < 900 ? 105 : 65));
      assert.ok(await toolbar.evaluate((bar) => bar.scrollWidth <= bar.clientWidth));
      assert.equal(await toolbar.locator('.views').count(), 0);
    }
    await page.setViewportSize(viewport);
    await button('Tailoring').press('Enter');
    const tailoringHeading = page.getByRole('heading', { name: 'Tailoring review', exact: true });
    await tailoringHeading.waitFor();
    await page.waitForFunction(() => document.activeElement?.id === 'tailoring-heading');
    const requirement = 'Deployment tooling, operational documentation and cross-team mentoring';
    const topic = page.getByLabel('Add a requirement');
    await topic.fill(requirement);
    await topic.press('Enter');
    await page.getByRole('group', { name: requirement }).waitFor();
    await page.setViewportSize({ width: 320, height: viewport.height });
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    await page.setViewportSize(viewport);
    await button('Back to design').tap();
    await button('Edit fields').tap();
    await button('Edit content').tap();
    await moveDown.press('Enter');
    await page
      .getByRole('status')
      .getByText(/moved to position 2/)
      .waitFor();
    await page.waitForFunction(() =>
      document.activeElement?.matches(
        '.content-list ol > li:last-child button[aria-disabled=true]',
      ),
    );
    assert.equal(
      await page
        .locator('.content-list ol > li')
        .last()
        .getByRole('button', { name: 'Move down' })
        .evaluate((node) => document.activeElement === node),
      true,
    );
    await button('Undo').tap();
    await page.getByRole('status').getByText('Change undone.', { exact: true }).waitFor();
    await moveDown.tap();
    await page
      .getByRole('status')
      .getByText(/moved to position 2/)
      .waitFor();
    await button('Back to page').tap();
    const paragraphs = page.locator('tf-resume-page p');
    assert.deepEqual(await paragraphs.allTextContents(), ['Closing text', 'Opening text']);
    await page.getByText(/Provisional content preview. Save/).waitFor();
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    await button('Save this resume').tap();
    await page.getByText('Saved.', { exact: true }).waitFor();

    await page.reload();
    await page.getByRole('button', { name: /Test resume/ }).tap();
    await button('Edit fields').tap();
    const canvas = page.locator('.workspace tf-document-preview');
    await canvas.waitFor();
    assert.deepEqual(
      (await canvas.getByRole('button').allTextContents()).map((text) => text.trim()),
      ['Closing text', 'Opening text'],
    );
    assert.equal(draft.version, 2);
    await page
      .locator('.workspace')
      .getByText('Selected content is unplaced. Review it in the design studio.')
      .waitFor();

    const columnPositions = (container) =>
      container.locator('.columns > div').evaluateAll((nodes) =>
        nodes.map((node) => {
          const rect = node.getBoundingClientRect();
          return { x: rect.x, y: rect.y };
        }),
      );
    const readingColumns = await columnPositions(canvas);
    assert.equal(readingColumns[0].x, readingColumns[1].x);
    assert.ok(readingColumns[0].y < readingColumns[1].y);

    const paperLayout = button('Full page');
    await toolbar.locator('.paper-toggle').waitFor();
    await paperLayout.tap();
    const paper = canvas.locator('[data-print-surface]');
    // Measurement can load print fonts before pagination. Surface layout errors in the test.
    await page.waitForFunction(
      () => {
        const preview = document.querySelector('.workspace tf-document-preview');
        return preview?.querySelector('.print-pages:not(.planning), [data-print-issue]');
      },
      undefined,
      { timeout: 20000 },
    );
    assert.equal(
      await canvas.locator('[data-print-issue]').count(),
      0,
      await canvas.locator('.print-status').innerText(),
    );
    await paper.first().waitFor();
    assert.ok((await paper.count()) > 1);
    assert.equal(await button('Reading view').getAttribute('aria-pressed'), 'true');
    const pageBounds = await paper.first().boundingBox();
    const previewBounds = await canvas.boundingBox();
    assert.ok(pageBounds && previewBounds && pageBounds.width <= previewBounds.width);
    assert.deepEqual(
      (await paper.locator('p').allTextContents()).slice(0, 2).map((text) => text.trim()),
      ['Closing text', 'Opening text'],
    );
    const paperColumns = await columnPositions(paper.first());
    assert.ok(paperColumns[0].x < paperColumns[1].x);
    assert.equal(await paper.getByRole('button').count(), 0);
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    await page.evaluate(() => document.fonts.ready.then(() => undefined));
    assert.ok(
      await page.evaluate(() =>
        Array.from(document.fonts).some(
          (face) => face.family === 'Noto Sans Variable' && face.status === 'loaded',
        ),
      ),
    );
    await button('Reading view').tap();
    await paper.first().waitFor({ state: 'detached' });

    // 200% effective viewport for a 640 by 800 CSS-pixel window.
    await page.setViewportSize({ width: 320, height: 400 });
    // Exercise a save label that wraps when the user applies wider text spacing.
    await page.addStyleTag({ content: '.toolbar [role=status] { letter-spacing: 0.12em; }' });
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    await page.locator('[data-inspector]').waitFor({ state: 'hidden' });
    await button('Opening text / Inspect Resume-only text').press('Enter');
    await button('More field options').press('Enter');
    // Angular transfers focus after rendering the content view.
    await page.locator('[data-inspector]:focus').waitFor();
    const wording = page.getByLabel('Edit wording in this resume');
    assert.equal(await wording.inputValue(), 'Opening text');
    await wording.focus();
    await wording.press('End');
    const position = () => wording.evaluate((node) => [scrollY, node.getBoundingClientRect().top]);
    const beforeTyping = await position();
    await wording.press('!');
    await page
      .getByRole('status')
      .getByText('Unsaved changes in this resume', { exact: true })
      .waitFor();
    await page.getByText('This resume only / Tailored here', { exact: true }).waitFor();
    assert.equal(await wording.inputValue(), 'Opening text!');
    assert.equal(await wording.evaluate((node) => document.activeElement === node), true);
    assert.deepEqual(await position(), beforeTyping);
    await button('Back to design').tap();
    await page.getByText('Save or undo the content changes before editing the design.').waitFor();
    assert.equal(await button('Save design to resume').isDisabled(), true);
    await button('Save content and continue').waitFor();
    await button('Review content changes').tap();
    assert.equal(await wording.inputValue(), 'Opening text!');
    await button('Undo').tap();
    await page.getByRole('status').getByText('Change undone.', { exact: true }).waitFor();
    assert.equal(await wording.inputValue(), 'Opening text');
    await button('Back to design').tap();
    await button('Review and sharing').tap();
    const review = page.locator('app-review-sharing');
    await review.getByLabel('Paper size').selectOption('1');
    await review.getByText('Frozen recipient wording').last().waitFor();
    await review.getByRole('checkbox').check();
    await review
      .getByRole('button', { name: 'Approve and save revision' })
      .click({ timeout: 20000 });
    await review.getByRole('button', { name: 'Retry saving revision' }).click();
    await review.getByRole('heading', { name: 'Revision 1' }).waitFor();
    await button('Manage sharing').tap();
    await review.locator('.sharing').waitFor();
    assert.equal(await review.locator('.review-preview').count(), 0);
    await review
      .getByRole('checkbox', { name: 'Allow recipient PDF downloads on this link' })
      .check();
    await review.getByText('Measurement and destinations', { exact: true }).click();
    for (const width of [966, 1440, 320]) {
      await page.setViewportSize({ width, height: 650 });
      const options = review.locator('.link-form details[open]');
      const bounds = await options.boundingBox();
      const grid = await review.locator('.share-grid').boundingBox();
      assert.ok(bounds.width >= grid.width * 0.8, 'Expanded settings use the sharing width');
      assert.ok(await options.evaluate((element) => element.scrollWidth <= element.clientWidth));
      const address = await options.locator('.destination span').first().boundingBox();
      const mode = await review.getByLabel(portfolio).boundingBox();
      if (width >= 966) assert.ok(address.x + address.width <= mode.x);
      else assert.ok(address.y + address.height <= mode.y);
    }
    await page.setViewportSize(viewport);
    const webMeasurement = review.getByRole('checkbox', { name: 'Web page activity' });
    assert.equal(await webMeasurement.isChecked(), false);
    await webMeasurement.press('Space');
    await review.getByLabel(portfolio).selectOption('Unmeasured');
    await review.getByRole('button', { name: 'Create web link' }).click();
    assert.equal(
      await review.getByRole('link', { name: 'Open web link' }).getAttribute('href'),
      webPath,
    );
    await review.getByText('Measurement and destinations', { exact: true }).click();
    assert.equal(await webMeasurement.isChecked(), false);
    assert.equal(await button('Withdraw link').count(), 0);
    await button('More').press('Enter');
    await review.getByRole('button', { name: 'Delivery settings', exact: true }).press('Enter');
    await review.getByText('Measurement requested', { exact: true }).waitFor();
    await review.getByRole('button', { name: 'Turn off measurement' }).press('Enter');
    await review.getByText('Measurement turned off', { exact: true }).waitFor();
    await review.getByRole('button', { name: 'Disable link to ' + portfolio }).press('Enter');
    await review
      .getByRole('list', { name: 'Destinations for this copy' })
      .getByText('Disabled', { exact: true })
      .waitFor();
    await review.getByRole('button', { name: 'Share from device' }).click();
    assert.equal(await page.evaluate(() => window.syntheticShare), 'http://localhost' + webPath);
    await review.getByRole('button', { name: 'Prepare hosted PDF' }).click();
    const hosted = review.getByRole('link', { name: 'Open hosted PDF' });
    await hosted.waitFor();
    assert.equal(await hosted.getAttribute('href'), viewerPath);
    await review.getByRole('button', { name: 'Prepare clean PDF' }).click();
    const clean = review.getByRole('link', { name: 'Download clean PDF' });
    await clean.waitFor();
    assert.equal(
      await clean.getAttribute('href'),
      distributions + '/' + exports.find((item) => !item.sharePath).id + '/pdf',
    );
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));

    await page.reload();
    await page.getByRole('button', { name: /Test resume/ }).tap();
    await button('Review and sharing').tap();
    await review.getByRole('button', { name: /Revision 1/ }).click();
    await review.getByRole('heading', { name: 'Revision 1' }).waitFor();
    await button('Manage sharing').tap();
    await review.locator('.sharing').waitFor();
    assert.equal(await review.locator('.review-preview').count(), 0);
    assert.equal(
      await review.getByRole('link', { name: 'Open web link' }).getAttribute('href'),
      webPath,
    );
    await clean.waitFor();
    await button('Back to review').tap();
    await review.getByRole('heading', { name: 'Revision 1' }).waitFor();

    await button('Close dialog').tap();
    await toolbar.getByRole('button', { name: 'Save design to resume' }).waitFor();
    const studioPanel = page.locator('tf-studio');
    await button('Sections').waitFor();
    await studioPanel.locator('.layout-cards').waitFor({ state: 'hidden' });
    await button('Live view').tap();
    await button('Opening text / Inspect Style').tap();
    const properties = studioPanel.locator('.properties');
    const inline = properties.locator('textarea');
    assert.equal(await inline.inputValue(), 'Opening text');
    await inline.fill('Temporary edit');
    await button('Live view').tap();
    await studioPanel.getByText('Temporary edit', { exact: true }).waitFor();
    await button('Back to design tools').tap();
    await studioPanel.getByRole('button', { name: 'Discard' }).tap();
    await studioPanel.getByRole('button', { name: 'Discard' }).waitFor({ state: 'hidden' });
    assert.equal(await inline.inputValue(), 'Opening text');
    await properties.getByRole('button', { name: 'Style', exact: true }).tap();
    await properties.getByLabel('Body Size (pt)', { exact: true }).fill('13');
    await properties.getByLabel('Body Size (pt)', { exact: true }).press('Tab');
    await button('Undo design change').tap();
    await button('Redo design change').tap();
    await properties.getByRole('button', { name: 'Reset Body Size to inherited' }).waitFor();
    assert.equal(await properties.getByLabel('Body Size (pt)', { exact: true }).inputValue(), '13');
    await button('Undo design change').tap();
    await properties.getByRole('button', { name: 'Content', exact: true }).tap();
    await inline.fill(' ');
    await studioPanel.getByRole('alert').waitFor();
    assert.equal(await button('Save wording').isDisabled(), true);
    await inline.fill('Revised opening');
    await button('Save wording').tap();
    await button('Live view').tap();
    await button('Revised opening / Inspect Style').waitFor();
    assert.equal(draft.version, 3);
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));

    await page.setViewportSize({ width: 1440, height: 920 });
    const revised = studioPanel.getByRole('button', { name: 'Revised opening / Inspect Style' });
    await revised.dblclick();
    const canvasEditor = studioPanel.locator('.inline-input');
    await canvasEditor.fill('Inline revision');
    await studioPanel.getByRole('button', { name: 'Save wording' }).waitFor();
    await studioPanel.getByRole('button', { name: 'Closing text / Inspect Style' }).click();
    await page.waitForFunction(
      () => document.querySelector('tf-studio .properties textarea')?.value === 'Closing text',
    );
    await inline.fill('Closing revision');
    await studioPanel.getByText('Inline revision', { exact: true }).waitFor();
    await studioPanel.getByText('Closing revision', { exact: true }).waitFor();
    await studioPanel.getByRole('button', { name: 'Discard' }).click();
    await revised.waitFor();
    await studioPanel.getByLabel('Canvas zoom').selectOption('125');
    await button('Print preview').click();
    await studioPanel.locator('.paper').first().waitFor({ state: 'attached' });
    await properties.waitFor({ state: 'hidden' });
    await button('Back to edit').click();
    await studioPanel.getByLabel('Canvas zoom').selectOption('100');
    await button('Toggle settings').click();
    await properties.waitFor({ state: 'hidden' });
    await button('Toggle settings').click();
    await button('Hide structure').click();
    await studioPanel.locator('.tools').waitFor({ state: 'hidden' });
    assert.equal(await properties.isVisible(), true);
    await button('Show structure').click();
    await button('Components').click();
    const tile = studioPanel.locator('.component-tile');
    const closing = studioPanel.getByRole('button', { name: 'Closing text / Inspect Style' });
    await tile.dragTo(closing);
    assert.equal(await tile.isVisible(), true);
    await tile.dragTo(revised);
    await properties.locator('select:visible').first().waitFor();
    assert.equal(
      await properties.locator('select:visible').first().inputValue(),
      'project-record@1',
    );
    await button('Undo design change').click();
    await button('Blocks').click();
    const blocks = studioPanel.locator('.tree button[draggable="true"]');
    const branch = studioPanel.locator('.tree .branch').first();
    await branch.click();
    await blocks.first().waitFor({ state: 'detached' });
    assert.equal(await blocks.count(), 0);
    await branch.click();
    await blocks.last().waitFor();
    const before = await blocks.allTextContents();
    assert.equal(before.length, 2);
    await blocks.first().dragTo(blocks.last());
    await button('Undo design change').click({ trial: true });
    assert.deepEqual(await blocks.allTextContents(), before.reverse());
    await button('Undo design change').click();
    await properties.getByRole('button', { name: 'Style', exact: true }).click();
    const color = properties.getByLabel('Body Color', { exact: true });
    await color.fill('#18417b');
    await color.press('Tab');
    await properties.getByRole('button', { name: 'Reset Body Color to inherited' }).click();
    await properties
      .getByRole('button', { name: 'Reset Body Color to inherited' })
      .waitFor({ state: 'hidden' });
    assert.equal(await color.inputValue(), '');
    await revised.click();
    await properties.getByRole('button', { name: 'Component', exact: true }).click();
    await button('New component for Project').click();
    const builder = studioPanel.locator('.builder');
    const action = (name) => builder.getByRole('button', { name, exact: true });
    await builder.getByLabel('Component name').fill('Project intro');
    const resumeNav = toolbar;
    assert.equal(await resumeNav.isVisible(), false);
    assert.ok((await builder.locator('header').boundingBox()).height < 75);
    await action('Preview data and zoom').click();
    await builder.getByLabel('Preview zoom').selectOption('110');
    await action('Done').click();
    await action('Heading').click();
    await action('Elements').click();
    await action('Text').dragTo(builder.locator('.drop'));
    await builder.locator('.row').nth(1).waitFor();
    await action('Move up').click();
    await action('Undo block change').click();
    await action('In resume').click();
    await builder.locator('.stage .inspect').first().waitFor();
    assert.equal(await builder.locator('.stage .inspect').count(), 2);
    await action('Preview').click();
    await builder.locator('[data-print-surface]').first().waitFor();
    await action('Back to edit').click();
    await action('Save component').click();
    await button('Apply Project intro to selected record').click();
    await button('Edit component').click();
    await builder.locator('.row').nth(1).waitFor();
    assert.equal(await builder.getByLabel('Component name').inputValue(), 'Project intro');
    await page.setViewportSize({ width: 390, height: 844 });
    assert.ok((await builder.locator('header').boundingBox()).height < 115);
    await action('Layers').click();
    await builder.locator('.layers').waitFor();
    await action('Elements').click();
    await builder.locator('.palette').waitFor();
    await page.setViewportSize({ width: 1440, height: 920 });
    await builder.getByLabel('Component name').fill('Unsaved rename');
    page.once('dialog', (dialog) => dialog.dismiss());
    await builder.locator('.back').click();
    assert.equal(await builder.getByLabel('Component name').inputValue(), 'Unsaved rename');
    page.once('dialog', (dialog) => dialog.accept());
    await builder.locator('.back').click();
    await properties.waitFor();
    await button('Edit component').click();
    assert.equal(await builder.getByLabel('Component name').inputValue(), 'Project intro');
    await builder.locator('.back').click();
    await properties.waitFor();
    await resumeNav.waitFor();
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
  } finally {
    await browser.close();
  }
});
