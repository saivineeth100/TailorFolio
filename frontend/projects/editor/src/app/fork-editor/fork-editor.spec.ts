import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Account } from 'core';
import { onTestFinished } from 'vitest';
import type { Entry } from '../profile-forms/records';
import { ForkEditor } from './fork-editor';

const workspace = '7ee17515-81a0-4ab6-a0eb-93e23ef28afb';
const id = '837d8d74-f6ab-4115-baf9-c39685ab3dcf';
const first = '46b37af6-936e-49f2-b5a5-5cb805c3a8db';
const second = 'd898d34a-19c2-4290-ae77-8f50911b5e1c';
const about = '4ece2f52-e954-473b-a486-ae175ab1c2ee';
const project = '77343c09-a1b0-4412-83a8-4a72e791de4a';
const credential = '501c802e-baa5-4586-9e6f-ca184dfaa0e2';
const path = '/v1/workspaces/' + workspace + '/resumes/' + id;
const designPath = '/v1/workspaces/' + workspace + '/design-studio/drafts/' + id;
const entries: Entry[] = [
  { id: about, kind: 'About', fields: { displayName: 'Mira Rao' } },
  { id: project, kind: 'Project', fields: { name: 'Dashboard' } },
  { id: credential, kind: 'Certification', fields: { credential: 'Certification' } },
];
function field(item: string, record: string, key: string, text: string, allowsWording = true) {
  return {
    target: { item: { draft: { workspace, value: id }, value: item }, key: { value: key } },
    source: { field: { record: { workspace, value: record }, key: { value: key } }, version: 1 },
    baseText: text,
    replacement: null,
    hidden: false,
    locked: false,
    sourceUnavailable: false,
    allowsWording,
    review: null,
  };
}
const overview = field(first, project, 'overview', 'Built a dashboard');
const name = field(first, project, 'name', 'Dashboard', false);
const description = field(second, credential, 'description', 'Credential description');
const title = field(second, credential, 'credential', 'Certification', false);
const preferences = { pinned: [], preferred: [], excluded: [] };
function version(version: number, fields: unknown[] = [overview, name, description, title]) {
  return {
    draft: { id, version, title: 'Platform', created: '2026-12-20T00:00:00Z' },
    fields,
    preferences,
  };
}

function editor(initial = version(1), loadPreview = false) {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const http = TestBed.inject(HttpTestingController);
  onTestFinished(() => http.verify());
  TestBed.inject(Account).check('editor').subscribe();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'owner', roles: ['User'] });
  const view = TestBed.createComponent(ForkEditor);
  view.componentRef.setInput('workspace', workspace);
  view.componentRef.setInput('id', id);
  view.componentRef.setInput('entries', entries);
  // Exercise the secondary field editor independently of the design library.
  view.componentInstance['mode'].set('Content');
  const root: HTMLElement = view.nativeElement;
  const update = () => view.detectChanges();
  update();
  http.expectOne(path).flush(initial);
  update();
  const offlinePreview = () =>
    http.expectOne(designPath).flush(null, { status: 503, statusText: 'Offline' });
  if (!loadPreview) offlinePreview();
  function click(label: string, parent = root) {
    const button = [...parent.querySelectorAll('button')].find(
      (b) => b.textContent?.trim() === label,
    );
    if (!button || button.disabled) throw new Error('Button unavailable ' + label);
    button.click();
    update();
  }
  function write(value: string) {
    const control = root.querySelector('textarea');
    if (!control) throw new Error('Wording control unavailable');
    control.value = value;
    control.dispatchEvent(new Event('input'));
    control.dispatchEvent(new Event('blur'));
    update();
  }
  function request() {
    http.expectOne('/v1/auth/csrf').flush({ token: 'fixture-token' });
    return http.expectOne({ method: 'POST', url: path + '/commands' });
  }
  return { click, write, root, update, http, request, offlinePreview, view };
}

it('stages per-field edits, reset, hide, lock, preferences and accessible reorder, then retries the same save', () => {
  const { click, write, root, update, http, request, offlinePreview } = editor();
  const preview = () => root.querySelector('tf-resume-page')?.textContent ?? '';
  write('My project overview');
  click('Hide field');
  expect(preview()).not.toContain('My project overview');
  click('Undo');
  expect(preview()).toContain('My project overview');
  click('Redo');
  click('Show field');
  click('Lock field');
  click('Description');
  write('My credential wording');
  click('Reset this field to saved wording');
  expect(preview()).toContain('Credential description');
  expect(preview()).toContain('My project overview');
  click('Credential');
  expect(root.querySelector('textarea')).toBeNull();
  const top = root.querySelector<HTMLElement>('.content-list ol > li');
  if (!top) throw new Error('First item unavailable');
  click('Move down', top);
  expect(preview().indexOf('Certification')).toBeLessThan(preview().indexOf('Dashboard'));
  click('Undo');
  expect(preview().indexOf('Dashboard')).toBeLessThan(preview().indexOf('Certification'));
  click('Redo');
  const projectPin = () =>
    Array.from(root.querySelectorAll('.preferences fieldset'))
      .find((group) => group.querySelector('legend')?.textContent?.includes('Dashboard'))
      ?.querySelector<HTMLInputElement>('input');
  const pin = projectPin();
  if (!pin) throw new Error('Preference unavailable');
  pin.click();
  update();

  click('Save this resume');
  const lost = request();
  expect(lost.request.body).toMatchObject({
    expectedVersion: 1,
    commands: [
      { item: first, key: 'overview', action: 'replace', text: 'My project overview' },
      { item: first, key: 'overview', action: 'lock' },
    ],
    itemOrder: [second, first],
    preferences: { pinned: [project], preferred: [], excluded: [] },
  });
  lost.flush(null, { status: 503, statusText: 'Offline' });
  update();
  click('Retry save');
  const retry = request();
  expect(retry.request.body).toEqual(lost.request.body);
  retry.flush({ id, version: 2 });
  http.expectOne(path).flush({
    ...version(2, [
      description,
      title,
      { ...overview, replacement: 'My project overview', locked: true },
      name,
    ]),
    preferences: { ...preferences, pinned: [project] },
  });
  update();
  offlinePreview();
  expect(root.querySelector('[role=status]')?.textContent).toContain('Saved.');
  expect(preview().indexOf('Certification')).toBeLessThan(preview().indexOf('Dashboard'));
  click('Undo');
  expect(projectPin()?.checked).toBe(false);
  click('Redo');
  expect(projectPin()?.checked).toBe(true);
});

it('retains distinct edits and asks before replacing overlapping edits from another tab', () => {
  const { click, write, root, update, http, request, offlinePreview } = editor();
  write('My project wording');
  click('Description');
  write('My credential wording');
  click('Save this resume');
  request().flush(null, { status: 412, statusText: 'Version mismatch' });
  update();
  click('Load latest version');
  http
    .expectOne(path)
    .flush(
      version(2, [
        { ...overview, replacement: 'Other tab wording' },
        name,
        description,
        { ...title, locked: true },
      ]),
    );
  update();
  offlinePreview();
  const conflicts = root.querySelector('.conflicts')?.textContent;
  expect(conflicts).toContain('My project wording');
  expect(conflicts).toContain('Other tab wording');
  expect(conflicts).not.toContain('My credential wording');
  click('Use latest');
  click('Save this resume');
  const save = request();
  expect(save.request.body).toMatchObject({
    expectedVersion: 2,
    commands: [
      { item: second, key: 'description', action: 'replace', text: 'My credential wording' },
    ],
  });
  save.flush({ id, version: 3 });
  http
    .expectOne(path)
    .flush(
      version(3, [
        { ...overview, replacement: 'Other tab wording' },
        name,
        { ...description, replacement: 'My credential wording' },
        { ...title, locked: true },
      ]),
    );
  update();
  offlinePreview();
  expect(root.querySelector('tf-resume-page')?.textContent).toContain('Other tab wording');
  expect(root.querySelector('tf-resume-page')?.textContent).toContain('My credential wording');
});

it('reviews summary v5, keeps local wording, and resets only the locked summary', () => {
  const summary = field(first, about, 'summary', 'Accepted summary v4');
  const lockedSummary = {
    ...summary,
    source: { ...summary.source, version: 4 },
    replacement: 'Builds tools',
    review: { version: 5, text: 'Corrected summary v5' },
    locked: true,
  };
  const localDescription = { ...description, replacement: 'Studied access management' };
  const { click, root, http, request, update, offlinePreview } = editor(
    version(2, [lockedSummary, localDescription, title]),
  );
  expect(root.querySelector('details')?.textContent).toContain('Accepted summary v4');
  expect(root.querySelector('details')?.textContent).toContain('Corrected summary v5');
  expect(root.querySelector('details')?.textContent).toContain('Builds tools');
  expect(root.querySelector('textarea')?.value).toBe('Builds tools');
  click('Keep this wording');
  click('Save this resume');
  const save = request();
  expect(save.request.body.commands).toEqual([
    {
      action: 'keep-local',
      item: first,
      key: 'summary',
      text: 'Builds tools',
      sourceVersion: 5,
    },
  ]);
  save.flush({ id, version: 3 });
  const adoptedSummary = {
    ...lockedSummary,
    source: { ...summary.source, version: 5 },
    baseText: 'Corrected summary v5',
    review: null,
  };
  http.expectOne(path).flush(version(3, [adoptedSummary, localDescription, title]));
  update();
  offlinePreview();
  expect(root.querySelector('textarea')?.value).toBe('Builds tools');
  expect(root.querySelector('.inspector')?.textContent).toContain(
    'Locked against automated changes.',
  );
  root.querySelector<HTMLElement>('.inspector summary')?.click();
  click('Reset this field to saved wording');
  expect(root.querySelector('textarea')?.value).toBe('Corrected summary v5');
  click('Save this resume');
  const reset = request();
  expect(reset.request.body.commands).toEqual([{ action: 'reset', item: first, key: 'summary' }]);
  reset.flush({ id, version: 4 });
  http
    .expectOne(path)
    .flush(version(4, [{ ...adoptedSummary, replacement: null }, localDescription, title]));
  update();
  offlinePreview();
  expect(root.querySelector('.inspector')?.textContent).toContain(
    'Locked against automated changes.',
  );
  click('Description');
  expect(root.querySelector('textarea')?.value).toBe('Studied access management');
});

function openPreview(http: HttpTestingController, draftVersion: number) {
  http.expectOne(designPath).flush({
    reference: { draft: id, draftVersion, version: 1 },
    design: { schema: 1, root: 'root', nodes: [], unplaced: [] },
    items: [],
  });
}

it('inspects the exact mapped field and labels local wording as provisional', () => {
  const { click, http, root, update, write } = editor(version(1), true);
  openPreview(http, 1);
  http.expectOne('/v1/auth/csrf').flush({ token: 'fixture-token' });
  const request = http.expectOne(designPath + '/preview');
  expect(request.request.body.expectedVersion).toBe(1);
  request.flush({
    owner: {
      root: {
        handle: 'root',
        role: 'Document',
        style: {},
        children: [
          { handle: 'overview', role: 'Text', text: 'Repeated wording', style: {}, children: [] },
          {
            handle: 'description',
            role: 'Text',
            text: 'Repeated wording',
            style: {},
            children: [],
          },
        ],
      },
      page: {},
      destinations: [],
    },
    ownerReferences: [
      { handle: 'overview', field: overview.target },
      { handle: 'description', field: description.target },
    ],
    diagnostics: [{ code: 'SOURCE_CHANGED', field: overview.target }],
  });
  update();
  const fragment = root.querySelector<HTMLButtonElement>(
    'button[aria-label$="Inspect Description"]',
  );
  expect(fragment?.textContent?.trim()).toBe('Repeated wording');
  fragment?.click();
  update();
  expect(root.querySelector('[data-inspector]')?.textContent?.trim()).toBe('Description');
  expect(root.querySelector('textarea')?.value).toBe('Credential description');
  expect(root.querySelector('.selected-text')).toBe(fragment);

  expect(root.querySelector('.diagnostics')?.textContent).toContain('A profile value changed.');
  const control = root.querySelector('textarea');
  control?.focus();
  write('Unsaved credential wording');
  expect(root.querySelector('textarea')).toBe(control);
  expect(root.querySelector('.preview [role=status]')?.textContent).toContain('Provisional');
  expect(root.querySelector('tf-resume-page')?.textContent).toContain('Unsaved credential wording');
  expect(root.querySelector('.diagnostics')).toBeNull();
  click('Undo');
  expect(root.querySelector('tf-document-preview')?.textContent).toContain('Repeated wording');
});

it('rejects a preview prepared for a different draft version', () => {
  const { http, root, update } = editor(version(1), true);
  openPreview(http, 2);
  update();
  expect(root.querySelector('.preview [role=status]')?.textContent).toContain('newer version');
  expect(root.querySelector('tf-document-preview')).toBeNull();
  http.expectNone(designPath + '/preview');
});

it('opens tailoring for a job-linked resume and reloads accepted wording through the saved draft', () => {
  const job = 'b230c9b2-a59b-4f77-a73c-4b4909989944';
  const proposal = 'bbbef284-c364-43d1-b36a-3a2a0e5a09a1';
  const initial = version(1);
  const linked = { ...initial, draft: { ...initial.draft, application: job } };
  const { click, root, http, update, offlinePreview, view } = editor(linked);
  view.componentInstance['open']('Tailoring');
  update();
  http.expectOne('/v1/workspaces/' + workspace + '/context/jobs/' + job).flush({
    version: 1,
    value: {
      id: job,
      label: 'Platform',
      role: 'Engineer',
      date: '2026-12-20',
      company: null,
      description: null,
      excludedRecords: [],
    },
  });
  update();
  const select = root.querySelector<HTMLSelectElement>(
    'app-tailoring-review #suggestions-heading ~ .actions select',
  );
  if (!select) throw Error('Missing suggestion field control');
  select.selectedIndex = 1;
  select.dispatchEvent(new Event('change'));
  update();
  click('Generate suggestion');
  http.expectOne('/v1/auth/csrf').flush({ token: 'fixture-token' });
  const submitted = http.expectOne({ method: 'POST', url: path + '/suggestions' });
  expect(submitted.request.headers.get('X-CSRF-TOKEN')).toBe('fixture-token');
  expect(submitted.request.body).toMatchObject({ item: first, key: 'overview' });
  submitted.flush({
    id: proposal,
    item: first,
    key: 'overview',
    draftVersion: 1,
    state: 'Pending',
    needsRefresh: false,
    sourceText: 'Built a dashboard',
    previousText: 'Built a dashboard',
    text: 'Built a deployment dashboard',
    reason: 'Matches recorded work',
  });
  update();
  click('Accept');
  http.expectOne('/v1/auth/csrf').flush({ token: 'fixture-token' });
  const accepted = http.expectOne({
    method: 'POST',
    url: path + '/suggestions/' + proposal + '/decision',
  });
  expect(accepted.request.body).toMatchObject({ expectedDraftVersion: 1, action: 'accept' });
  accepted.flush({ draftVersion: 2, error: null });
  const changed = version(2, [
    { ...overview, replacement: 'Built a deployment dashboard' },
    name,
    description,
    title,
  ]);
  http.expectOne(path).flush({ ...changed, draft: { ...changed.draft, application: job } });
  update();
  view.componentInstance['open']('Content');
  update();
  offlinePreview();
  update();
  expect(root.querySelector('textarea')?.value).toBe('Built a deployment dashboard');
});
