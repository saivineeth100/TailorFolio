import { onTestFinished } from 'vitest';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Account } from 'core';
import {
  type ComponentFixture,
  DeferBlockBehavior,
  DeferBlockState,
  TestBed,
} from '@angular/core/testing';
import { App } from './app';
import { fork, master, project } from './workflow';
import { exampleDraft, sampleProfile } from './sample-profile.fixture';

function demo({ delayList = false } = {}) {
  TestBed.configureTestingModule({
    deferBlockBehavior: DeferBlockBehavior.Manual,
    providers: [provideHttpClient(), provideHttpClientTesting()],
  });
  const http = TestBed.inject(HttpTestingController);
  onTestFinished(() => http.verify());
  TestBed.inject(Account).check('editor').subscribe();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'owner', roles: ['User'] });
  const view = TestBed.createComponent(App);
  http.expectOne('/v1/workspaces/current').flush({ id: 'w' });
  const profile = http.expectOne('/v1/workspaces/w/profile');
  const resumes = http.expectOne('/v1/workspaces/w/resumes');
  profile.flush({ ownerId: 'owner', entries: [], next: null });
  if (!delayList) resumes.flush({ drafts: [], next: null });
  const root: HTMLElement = view.nativeElement;
  view.detectChanges();
  function click(text: string) {
    const target = Array.from(root.querySelectorAll('button')).find((button) =>
      button.textContent?.includes(text),
    );
    if (!target) throw Error('Button missing');
    target.click();
    view.detectChanges();
  }
  function type(selector: string, value: string) {
    const control = root.querySelector<HTMLInputElement>(selector);
    if (!control) throw Error('Control missing');
    control.value = value;
    control.dispatchEvent(new Event('input'));
    view.detectChanges();
  }
  return { root, click, type, http, view, resumes };
}

async function renderEditor(view: ComponentFixture<App>) {
  const [editor] = await view.getDeferBlocks();
  await editor.render(DeferBlockState.Complete);
}

it('cancels a pending list on profile failure and can retry the list independently', () => {
  const { view, http } = demo();
  view.destroy();
  const reopened = TestBed.createComponent(App);
  const root: HTMLElement = reopened.nativeElement;
  const offline = { status: 503, statusText: 'Offline' };
  http.expectOne('/v1/workspaces/current').flush({ id: 'w' });
  const pending = http.expectOne('/v1/workspaces/w/resumes');
  http.expectOne('/v1/workspaces/w/profile').flush(null, offline);
  expect(pending.cancelled).toBe(true);
  reopened.detectChanges();
  root.querySelector<HTMLButtonElement>('main button')!.click();
  http.expectOne('/v1/workspaces/current').flush({ id: 'w' });
  http.expectOne('/v1/workspaces/w/resumes').flush(null, offline);
  http.expectOne('/v1/workspaces/w/profile').flush({ ownerId: 'owner', entries: [], next: null });
  reopened.detectChanges();
  expect(root.textContent).toContain('Could not load saved resumes');
  root.querySelector<HTMLButtonElement>('p[role=status] button')!.click();
  http.expectOne('/v1/workspaces/w/resumes').flush({ drafts: [], next: null });
  reopened.detectChanges();
  expect(root.textContent).toContain('Create your first resume');
});

it('adds saved sample resumes and can open their Design Studio after reloading', async () => {
  const { root, click, http, view } = demo();
  const base = '/v1/workspaces/w';
  const studio = base + '/design-studio';
  const id = crypto.randomUUID();
  const date = '2026-12-26T00:00:00Z';
  const sample = { id, version: 1, title: '.NET SDK Developer', created: date };
  const drafts = {
    drafts: [sample, { ...sample, id: crypto.randomUUID(), title: 'FinTech Systems Architect' }],
    next: null,
  };
  const profile = {
    ownerId: 'owner',
    next: null,
    entries: [
      {
        workspace: 'w',
        id: crypto.randomUUID(),
        kind: 'About',
        version: 1,
        parentId: null,
        manualOnly: false,
        fields: [
          {
            key: 'displayName',
            value: 'Name returned by API',
            visibility: 'Eligible',
            manualOnly: false,
            descriptive: false,
            label: null,
          },
        ],
      },
    ],
  };
  function addSamples() {
    click('Add sample resumes');
    http.expectOne('/v1/auth/csrf').flush({ token: 'sample' });
    return http.expectOne({ method: 'POST', url: base + '/resumes/sample' });
  }
  addSamples().flush(null, { status: 503, statusText: 'Offline' });
  view.detectChanges();
  expect(root.querySelector('[role=status]')?.textContent).toContain('Try adding them again');
  addSamples().flush(drafts);
  http.expectOne(base + '/profile').flush(profile);
  view.detectChanges();
  expect(root.querySelector('.cards')?.textContent).toContain('.NET SDK Developer');
  expect(root.querySelector('.cards')?.textContent).toContain('FinTech Systems Architect');
  click('Master profile');
  expect(root.querySelector<HTMLInputElement>('#profile-displayName')?.value).toBe(
    'Name returned by API',
  );
  view.destroy();

  const reloaded = TestBed.createComponent(App);
  http.expectOne('/v1/workspaces/current').flush({ id: 'w' });
  http.expectOne(base + '/profile').flush(profile);
  http.expectOne(base + '/resumes').flush(drafts);
  reloaded.detectChanges();
  const editor: HTMLElement = reloaded.nativeElement;
  expect(editor.textContent).not.toContain('Add sample resumes');
  editor.querySelector<HTMLButtonElement>('.cards .open-draft')?.click();
  reloaded.detectChanges();
  await renderEditor(reloaded);
  http.expectOne(base + '/resumes/' + id).flush({
    draft: sample,
    fields: [],
    preferences: { pinned: [], preferred: [], excluded: [] },
  });
  reloaded.detectChanges();
  const designEndpoint = studio + '/drafts/' + id;
  expect(editor.querySelector('nav.views')).toBeNull();
  expect(editor.querySelector('app-draft-design')).not.toBeNull();
  const design = { schema: 1, root: 'root', nodes: [], unplaced: [] };
  http
    .expectOne(designEndpoint)
    .flush({ design, items: [], reference: { draft: id, draftVersion: 1, version: 0 } });
  http
    .expectOne(studio + '/library')
    .flush({ templates: [], themes: [], fonts: [], components: [], records: [] });
  reloaded.detectChanges();
  http.expectOne('/v1/auth/csrf').flush({ token: 'sample' });
  http.expectOne(designEndpoint + '/preview').flush({
    owner: {
      root: { handle: 'root', role: 'Text', text: 'Sample wording', style: {}, children: [] },
      page: {},
      destinations: [],
    },
    ownerReferences: [],
    diagnostics: [],
  });
  reloaded.detectChanges();
  expect(editor.querySelector('app-draft-design h1')?.textContent).toContain(
    'Design for .NET SDK Developer',
  );
  expect(editor.querySelector('tf-document-preview')?.textContent).toContain('Sample wording');
});

function loadContext(http: HttpTestingController, view: { detectChanges(): void }) {
  http.expectOne('/v1/workspaces/w/context/jobs').flush([]);
  http.expectOne('/v1/workspaces/w/context/evidence').flush([]);
  http
    .expectOne('/v1/workspaces/w/context/vocabulary')
    .flush({ version: 0, value: { terms: [], tags: [] } });
  view.detectChanges();
}
function finishDraft(http: HttpTestingController, record: string, key: string, text: string) {
  http.expectOne('/v1/auth/csrf').flush({ token: 'sample' });
  const job = http.expectOne({ method: 'POST', url: '/v1/workspaces/w/context/jobs' });
  const application = job.request.body.value.id;
  job.flush({ version: 1 });
  http.expectOne('/v1/auth/csrf').flush({ token: 'sample' });
  const request = http.expectOne({ method: 'POST', url: '/v1/workspaces/w/resumes' });
  expect(request.request.body).toMatchObject({
    application,
    expectedApplicationVersion: 1,
    selections: [{ record, version: 1, fields: [key] }],
  });
  expect(JSON.stringify(request.request.body)).not.toMatch(/Private job|Owner only/);
  const id = request.request.body.requestId;
  request.flush({ id, version: 1 });
  return {
    id,
    snapshot: {
      draft: { id, version: 1, title: 'Intern', created: '2026-12-26T00:00:00Z' },
      fields: [
        {
          target: {
            item: { draft: { workspace: 'w', value: id }, value: crypto.randomUUID() },
            key: { value: key },
          },
          source: {
            field: { record: { workspace: 'w', value: record }, key: { value: key } },
            version: 1,
          },
          baseText: text,
          replacement: null,
          hidden: false,
          locked: false,
          review: null,
          sourceUnavailable: false,
          allowsWording: key === 'summary',
        },
      ],
      preferences: { pinned: [], preferred: [], excluded: [] },
    },
  };
}
it('creates from incomplete data without exposing notes or job instructions', async () => {
  const { root, click, type, http, view, resumes } = demo({ delayList: true });
  click('Master profile');
  type('input', 'Student');
  const access = root.querySelector<HTMLSelectElement>('.policy select')!;
  access.value = 'Eligible';
  access.dispatchEvent(new Event('change'));
  type('label:last-child textarea', 'Owner only');
  click('Save profile');
  http.expectOne('/v1/auth/csrf').flush({ token: 'sample' });
  const profile = http.expectOne({ method: 'POST', url: '/v1/workspaces/w/profile' });
  const record = profile.request.body.id;
  profile.flush({ id: record, version: 1 });
  view.detectChanges();
  click('My resumes');
  click('Create a resume');
  loadContext(http, view);
  type('[formControlName=role]', 'Intern');
  type('[formControlName=description]', 'Private job');
  click('Create draft');
  const { id, snapshot } = finishDraft(http, record, 'displayName', 'Student');
  view.detectChanges();
  await renderEditor(view);
  http.expectOne('/v1/workspaces/w/resumes/' + id).flush(snapshot);
  view.detectChanges();
  http
    .expectOne('/v1/workspaces/w/design-studio/library')
    .flush({ templates: [], themes: [], fonts: [], components: [], records: [] });
  http.expectOne('/v1/workspaces/w/design-studio/drafts/' + id).flush(null, {
    status: 503,
    statusText: 'Offline',
  });
  view.detectChanges();
  expect(root.querySelector('app-draft-design')).not.toBeNull();
  const page = root.querySelector('.preview tf-resume-page');
  expect(page?.querySelector('h1')?.textContent).toBe('Student');
  expect(page?.querySelector('h2')).toBeNull();
  expect(page?.textContent).not.toMatch(/Owner only|Private job|TallyConnector/);
  // The list was requested before the new draft existed.
  resumes.flush({ drafts: [], next: null });
  click('My resumes');
  expect(root.querySelector('.cards')?.textContent).toContain('Intern');
});
it('projects profile records in their supplied order', () => {
  const initial = project(sampleProfile);
  expect(initial.name).toBe('Example applicant');
  expect(initial.recordSections?.flatMap(({ records }) => records.map(({ kind }) => kind))).toEqual(
    ['About', 'Project', 'Achievement', 'Education'],
  );
});

it('keeps the accepted version and edits when projecting a copy after profile changes', () => {
  const copy = fork(exampleDraft, 3, 'Copy', 'Employer', 'Internal description');
  const updated = master(
    sampleProfile.entries.map((entry) => ({
      ...entry,
      fields: {
        ...entry.fields,
        ...(entry.kind === 'About' ? { displayName: 'New name' } : {}),
        ...(entry.kind === 'Education' ? { credential: 'New qualification' } : {}),
      },
    })),
    sampleProfile.version + 1,
  );
  expect(copy.version).toBe(sampleProfile.version);
  const projected = project(updated, copy);
  expect(projected).toEqual(project(sampleProfile, exampleDraft));
  expect(projected.name).toBe('Example applicant');
  const records = projected.recordSections?.flatMap((section) => section.records);
  expect(records?.find((item) => item.kind === 'About')?.fields['summary']).toBe(
    exampleDraft.edits.summary,
  );
  expect(records?.find((item) => item.kind === 'Project')?.fields['overview']).toBe(
    exampleDraft.edits.project,
  );
  expect(records?.find((item) => item.kind === 'Achievement')?.fields['text']).toBe(
    exampleDraft.edits.achievement,
  );
  expect(records?.find((item) => item.kind === 'Education')?.fields['credential']).toBe(
    'Example qualification',
  );
});

it('keeps an accepted email in the header only until it becomes hidden', () => {
  const contact = (email: string, visibility: 'Eligible' | 'Hidden') =>
    master(
      [
        {
          kind: 'Contact',
          id: 'contact',
          fields: { email },
          policies: { email: { visibility, manualOnly: false } },
        },
      ],
      1,
    );
  const draft = fork(contact('first@example.invalid', 'Eligible'), 1, 'Developer');
  const updated = project(contact('next@example.invalid', 'Eligible'), draft);
  expect(updated.email).toBe('first@example.invalid');
  expect(updated.recordSections?.[0].records[0].fields).toEqual({});
  expect(project(contact('next@example.invalid', 'Hidden'), draft).email).toBe('');
});

it('preserves separate accepted project fields and suppresses newly hidden wording', () => {
  const initial = master(
    ['first-private', 'second-private'].map((id) => ({
      id,
      kind: 'Project',
      fields: { name: 'Name ' + id[0], overview: 'Overview ' + id[0], notes: 'Private note' },
      policies: {
        name: { visibility: 'Eligible', manualOnly: false },
        overview: { visibility: 'Eligible', manualOnly: false },
        notes: { visibility: 'Eligible', manualOnly: false },
      },
    })),
    1,
  );
  const draft = { ...fork(initial, 1, 'Role'), edits: { project: 'Tailored first overview' } };
  const view = project(initial, draft);
  expect(view.recordSections?.[0].records.map((record) => record.fields)).toEqual([
    { name: 'Name f', overview: 'Tailored first overview' },
    { name: 'Name s', overview: 'Overview s' },
  ]);
  expect(JSON.stringify(view)).not.toMatch(/first-private|second-private|Private note/);
  const hidden = master(
    initial.entries.map((entry) =>
      entry.id === 'first-private'
        ? {
            ...entry,
            policies: { ...entry.policies, overview: { visibility: 'Hidden', manualOnly: false } },
          }
        : entry,
    ),
    2,
  );
  expect(project(hidden, draft).recordSections?.[0].records[0].fields).toEqual({ name: 'Name f' });
  expect(project(initial, draft)).toEqual(view);
});

it('keeps private fields out of drafts, retries the same revision and reopens manual settings', async () => {
  const { click, type, root, http, view } = demo();
  click('Master profile');
  type('[name=displayName]', 'Private');
  type('[name=summary]', 'Selected');
  const pick = root.querySelector<HTMLSelectElement>('[aria-label="Summary visibility"]')!;
  pick.value = 'Eligible';
  pick.dispatchEvent(new Event('change'));
  root.querySelector<HTMLInputElement>('[aria-label="Summary manual only"]')!.click();
  root.querySelector<HTMLInputElement>('.privacy input')!.click();
  click('Save profile');
  const post = () => {
    http.expectOne('/v1/auth/csrf').flush({ token: 'sample' });
    const req = http.expectOne({ method: 'POST', url: '/v1/workspaces/w/profile' });
    expect(req.request.headers.get('X-CSRF-TOKEN')).toBe('sample');
    return req;
  };
  const first = post();
  const body = first.request.body;
  expect(body).toMatchObject({
    expectedVersion: 0,
    manualOnly: true,
    fields: [
      { key: 'displayName', visibility: 'Private' },
      { key: 'summary', visibility: 'Eligible', manualOnly: true },
    ],
  });
  first.flush(null, { status: 503, statusText: 'Offline' });
  view.detectChanges();
  const warning = new Event('beforeunload', { cancelable: true });
  window.dispatchEvent(warning);
  expect(warning.defaultPrevented).toBe(true);
  click('Retry save');
  const retry = post();
  expect(retry.request.body).toEqual(body);
  retry.flush({ id: body.id, version: 1 });
  view.detectChanges();
  expect(root.textContent).toContain('Saved');
  click('My resumes');
  click('Create a resume');
  loadContext(http, view);
  type('[formControlName=role]', 'Intern');
  click('Create draft');
  const { id, snapshot } = finishDraft(http, body.id, 'summary', 'Selected');
  view.detectChanges();
  await renderEditor(view);
  http.expectOne('/v1/workspaces/w/resumes/' + id).flush(snapshot);
  view.detectChanges();
  http
    .expectOne('/v1/workspaces/w/design-studio/library')
    .flush({ templates: [], themes: [], fonts: [], components: [], records: [] });
  http.expectOne('/v1/workspaces/w/design-studio/drafts/' + id).flush(null, {
    status: 503,
    statusText: 'Offline',
  });
  view.detectChanges();
  expect(root.querySelector('.preview tf-resume-page')?.textContent).toContain('Selected');
  expect(root.querySelector('.preview tf-resume-page')?.textContent).not.toContain('Private');
  view.destroy();
  const reopened = TestBed.createComponent(App);
  http.expectOne('/v1/workspaces/current').flush({ id: 'w' });
  const entry = {
    ...body,
    version: 1,
    workspace: 'w',
    parentId: null,
    fields: body.fields.map((f: object) => ({ ...f, descriptive: false })),
  };
  http
    .expectOne('/v1/workspaces/w/profile')
    .flush({ ownerId: 'owner', entries: [entry], next: body.id });
  http
    .expectOne('/v1/workspaces/w/profile?after=' + body.id)
    .flush({ ownerId: 'owner', entries: [], next: null });
  http.expectOne('/v1/workspaces/w/resumes').flush({ drafts: [snapshot.draft], next: null });
  reopened.detectChanges();
  (reopened.nativeElement as HTMLElement)
    .querySelector<HTMLButtonElement>('.cards .open-draft')
    ?.click();
  reopened.detectChanges();
  await renderEditor(reopened);
  http.expectOne('/v1/workspaces/w/resumes/' + id).flush(snapshot);
  reopened.detectChanges();
  http
    .expectOne('/v1/workspaces/w/design-studio/library')
    .flush({ templates: [], themes: [], fonts: [], components: [], records: [] });
  http.expectOne('/v1/workspaces/w/design-studio/drafts/' + id).flush(null, {
    status: 503,
    statusText: 'Offline',
  });
  reopened.detectChanges();
  expect((reopened.nativeElement as HTMLElement).querySelector('.preview')?.textContent).toContain(
    'Selected',
  );
  (reopened.nativeElement as HTMLElement)
    .querySelector<HTMLButtonElement>('.toolbar button')
    ?.click();
  reopened.detectChanges();
  const opened: HTMLElement = reopened.nativeElement;
  Array.from(opened.querySelectorAll('button'))
    .find((button) => button.textContent.trim() === 'Master profile')!
    .click();
  reopened.detectChanges();
  expect(opened.querySelector<HTMLInputElement>('[name=displayName]')?.value).toBe('Private');
  expect(opened.querySelectorAll('.privacy input:checked')).toHaveLength(2);
  expect(opened.querySelector('aside')?.textContent).not.toContain('Private');
});

it('sends dates at the validated precision and preserves whitespace in prose', () => {
  const { click, type, http } = demo();
  click('Master profile');
  click('Employment');
  type('[name=start]', ' 2024-02 ');
  type('[name=overview]', '  First line\n  Second line');
  click('Save profile');
  http.expectOne('/v1/auth/csrf').flush({ token: 'ok' });
  const save = http.expectOne('/v1/workspaces/w/profile');
  expect(save.request.body.fields).toEqual(
    expect.arrayContaining([
      expect.objectContaining({ key: 'start', value: '2024-02' }),
      expect.objectContaining({ key: 'overview', value: '  First line\n  Second line' }),
    ]),
  );
  save.flush({ id: save.request.body.id, version: 1 });
});

it('commits the parent first and preserves unsaved children on a version conflict', () => {
  const { click, type, root, http, view } = demo();
  click('Master profile');
  click('Employment');
  type('[name=employer]', 'Company');
  type('[name=start]', '2027');
  type('[name=end]', '2026');
  expect(root.textContent).toContain('Fix dates');
  type('[name=end]', '2028');
  click('+ Add achievement');
  type('[name=text]', 'First');
  click('Save profile');
  function next() {
    http.expectOne('/v1/auth/csrf').flush({ token: 'ok' });
    return http.expectOne('/v1/workspaces/w/profile');
  }
  const parent = next();
  expect(parent.request.body.kind).toBe('Employment');
  parent.flush({ id: parent.request.body.id, version: 1 });
  const child = next();
  expect(child.request.body.parentId).toBe(parent.request.body.id);
  child.flush(null, { status: 412, statusText: 'Conflict' });
  view.detectChanges();
  expect(root.textContent).toContain('newer version');
  expect(root.querySelector<HTMLTextAreaElement>('[name=text]')?.value).toBe('First');
  click('Retry save');
  const retry = next();
  expect(retry.request.body).toEqual(child.request.body);
  retry.flush({ id: child.request.body.id, version: 1 });
  view.detectChanges();
  expect(root.querySelector('[name=parentId]')?.matches(':disabled')).toBe(true);
});

it('lists memberships without loading drafts and keeps the viewer library read-only', () => {
  const { view, http } = demo();
  view.destroy();
  const path = location.href;
  const directory = {
    id: 'w',
    spaces: [
      { id: 'w', name: 'Personal workspace', role: 'Admin', owned: true },
      { id: 'team', name: 'Studio', role: 'Viewer', owned: false },
    ],
  };
  try {
    history.replaceState(null, '', '?view=workspaces');
    const listing = TestBed.createComponent(App);
    http.expectOne('/v1/workspaces/current').flush(directory);
    listing.detectChanges();
    const list: HTMLElement = listing.nativeElement;
    expect(list.querySelectorAll('.directory a')).toHaveLength(2);
    const team = list.querySelector<HTMLAnchorElement>('a[href*="workspace=team"]')!;
    expect(team.textContent).toContain('Viewer');
    http.verify();
    history.replaceState(null, '', team.href);
    listing.destroy();

    const detail = TestBed.createComponent(App);
    http.expectOne('/v1/workspaces/current').flush(directory);
    http
      .expectOne('/v1/workspaces/team/profile')
      .flush({ ownerId: 'owner', entries: [], next: null });
    http.expectOne('/v1/workspaces/team/resumes').flush({ drafts: [], next: null });
    detail.detectChanges();
    const root: HTMLElement = detail.nativeElement;
    const tabs = Array.from(
      root.querySelectorAll<HTMLButtonElement>('nav[aria-label="Workspace sections"] button'),
    );
    expect(tabs.map((button) => button.textContent.trim())).toEqual(['Drafts', 'Saved resumes']);
    tabs[1].click();
    http.expectOne('/v1/workspaces/team/library?sharing=false').flush([
      {
        id: 'revision',
        draft: 'draft',
        name: 'Application',
        title: 'Resume',
        number: 1,
        created: '2026-12-01T00:00:00Z',
        draftVersion: 2,
        designVersion: 1,
        published: false,
        activeLinks: 0,
        links: 0,
      },
    ]);
    detail.detectChanges();
    expect(root.textContent).toContain('Application');
    expect(root.querySelector('button.open')).not.toBeNull();
    expect(root.textContent).not.toContain('Manage sharing');
    expect(root.textContent).not.toContain('Shared only');
    expect(root.textContent).not.toContain('Restore as copy');
    expect(root.textContent).not.toContain('Master profile');
  } finally {
    history.replaceState(null, '', path);
  }
});

it('combines saved revisions and sharing while respecting each resume role', () => {
  const { view, http } = demo();
  view.destroy();
  const workspace = TestBed.createComponent(App);
  http.expectOne('/v1/workspaces/current').flush({
    id: 'team',
    spaces: [
      {
        id: 'team',
        name: 'Studio',
        role: 'Editor',
        owned: false,
        access: { rights: ['Edit', 'Share'], overrides: { restricted: [] } },
      },
    ],
  });
  http
    .expectOne('/v1/workspaces/team/profile')
    .flush({ ownerId: 'owner', entries: [], next: null });
  http.expectOne('/v1/workspaces/team/resumes').flush({ drafts: [], next: null });
  workspace.detectChanges();
  const root: HTMLElement = workspace.nativeElement;
  const tabs = Array.from(
    root.querySelectorAll<HTMLButtonElement>('nav[aria-label="Workspace sections"] button'),
  );
  expect(tabs.map((tab) => tab.textContent.trim())).toEqual(['Drafts', 'Saved resumes']);
  tabs[1].click();
  const revision = {
    id: 'first',
    draft: 'draft',
    title: 'Resume',
    number: 1,
    created: '2026-12-01T00:00:00Z',
    draftVersion: 2,
    designVersion: 1,
    published: false,
    activeLinks: 1,
    links: 1,
  };
  http
    .expectOne('/v1/workspaces/team/library?sharing=false')
    .flush([revision, { ...revision, id: 'other', draft: 'restricted', activeLinks: 0, links: 0 }]);
  workspace.detectChanges();
  const rows = root.querySelectorAll('.versions li');
  expect(rows).toHaveLength(2);
  expect(rows[0].textContent).toContain('Open revision');
  expect(rows[0].textContent).toContain('Manage sharing');
  expect(rows[0].textContent).toContain('1 active link');
  expect(rows[1].textContent).not.toContain('Manage sharing');
  root.querySelector<HTMLInputElement>('.shared-filter input')!.click();
  http.expectOne('/v1/workspaces/team/library?sharing=true').flush([revision]);
  workspace.detectChanges();
  expect(root.querySelectorAll('.versions li')).toHaveLength(1);
});
