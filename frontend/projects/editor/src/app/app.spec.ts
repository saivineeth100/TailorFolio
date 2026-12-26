import { onTestFinished } from 'vitest';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Account } from 'core';
import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { examples, fork, master, mira, project } from './workflow';

function demo(sample = true) {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const http = TestBed.inject(HttpTestingController);
  onTestFinished(() => http.verify());
  TestBed.inject(Account).check('editor').subscribe();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'owner', roles: ['User'] });
  const view = TestBed.createComponent(App);
  http.expectOne('/v1/workspaces/current').flush({ id: 'w' });
  http.expectOne('/v1/workspaces/w/profile').flush({ ownerId: 'owner', entries: [], next: null });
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
  function compare() {
    root.querySelector('summary')?.click();
    expect(root.querySelector('details')?.open).toBe(true);
  }
  if (sample) click('Try sample');
  return { root, click, type, compare, http, view };
}
it('shows the current edit scope and temporary destination throughout draft creation', () => {
  const { root, click, type } = demo();
  function checkScope(scope: string) {
    const status = root.querySelector('[role=status]')?.textContent;
    expect(status).toContain(scope);
    expect(status).toContain('this tab until reload');
  }
  click('Master profile');
  checkScope('Master profile only');
  click('My resumes');
  click('Create a resume');
  type('input', 'Architect');
  expect(root.querySelector('.destination')?.textContent).toContain(
    'New private draft - This tab only until reload',
  );
  click('Create draft');
  checkScope('only - Architect');
  click('Projects');
  checkScope('only - Architect');
});
it('keeps the master and sibling unchanged and resets only the chosen wording', () => {
  const { root, click, type, compare } = demo();
  click('Platform engineer');
  expect(root.querySelector('[role=status]')?.textContent).toContain('Draft #1 only');
  type('textarea', 'Local wording');
  click('Projects');
  type('textarea', 'Local project');
  expect(root.querySelector('.preview')?.textContent).toContain('Local project');
  compare();
  click('Reset to original');
  expect(root.querySelector('textarea')?.value).toBe(mira.selection.values.project);
  click('My resumes');
  click('Team lead');
  expect(root.querySelector('textarea')?.value).toBe(examples[1].edits.summary);
  click('My resumes');
  click('Master profile');
  expect(root.querySelector('textarea')?.value).toBe(mira.selection.values.summary);
  type('textarea', 'New source');
  click('My resumes');
  click('Platform engineer');
  expect(root.querySelector('textarea')?.value).toBe('Local wording');
  compare();
  expect(root.querySelector('details')?.textContent).toContain(mira.selection.values.summary);
  expect(root.querySelector('details')?.textContent).toContain('New source');
});
function loadContext(http: HttpTestingController, view: { detectChanges(): void }) {
  http.expectOne('/v1/workspaces/w/context/jobs').flush([]);
  http.expectOne('/v1/workspaces/w/context/evidence').flush([]);
  http
    .expectOne('/v1/workspaces/w/context/vocabulary')
    .flush({ version: 0, value: { terms: [], tags: [] } });
  view.detectChanges();
}
it('creates from incomplete data without exposing notes or job instructions', () => {
  const { root, click, type, http, view } = demo();
  click('Start empty');
  click('Clear and start');
  type('input', 'Student');
  const access = root.querySelector<HTMLSelectElement>('.policy select')!;
  access.value = 'Eligible';
  access.dispatchEvent(new Event('change'));
  type('label:last-child textarea', 'Owner only');
  click('My resumes');
  click('Create a resume');
  loadContext(http, view);
  type('input', 'Intern');
  type('textarea', 'Private job');
  click('Create draft');
  for (const selector of ['.preview', 'dialog']) {
    const page = root.querySelector(selector + ' tf-resume-page');
    expect(page?.querySelector('h1')?.textContent).toBe('Student');
    expect(page?.querySelector('h2')).toBeNull();
    expect(page?.textContent).not.toMatch(/Owner only|Private job|Mira/);
  }
});
it('keeps the accepted version and edits when projecting a copy after profile changes', () => {
  const copy = fork(examples[0], 3, 'Copy', 'Employer', 'Internal description');
  const updated = master(
    mira.entries.map((entry) => ({
      ...entry,
      fields: {
        ...entry.fields,
        ...(entry.kind === 'About' ? { displayName: 'New name' } : {}),
        ...(entry.kind === 'Education' ? { credential: 'New qualification' } : {}),
      },
    })),
    mira.version + 1,
  );
  expect(copy.version).toBe(mira.version);
  expect(project(updated, copy)).toMatchObject({
    name: mira.selection.values.name,
    email: mira.selection.values.email,
    sections: [],
    recordSections: [
      { heading: 'Summary', records: [{ fields: { summary: examples[0].edits.summary } }] },
      { heading: 'Contacts', records: [{ fields: {} }] },
      { heading: 'Projects', records: [{ fields: { overview: examples[0].edits.project } }] },
      { heading: 'Achievements', records: [{ fields: { text: examples[0].edits.achievement } }] },
      {
        heading: 'Education',
        records: [{ fields: { credential: mira.selection.values.education } }],
      },
    ],
  });
});

it('uses the record renderer in both previews and keeps credential wording read only', () => {
  const { root, click } = demo();
  click('Platform engineer');
  click('Education');
  const field = root.querySelector('textarea')!;
  expect(field.readOnly).toBe(true);
  expect(field.value).toBe('BSc Computer Science');
  for (const preview of root.querySelectorAll('.preview, dialog')) {
    expect(preview.querySelector('tf-record-block h3')?.textContent).toBe('BSc Computer Science');
  }
  expect(root.querySelector('dialog')?.textContent).not.toContain('Add a visible project name');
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

it('keeps private fields out of drafts, retries the same revision and reopens manual settings', () => {
  const { click, type, root, http, view } = demo(false);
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
  type('input', 'Intern');
  click('Create draft');
  expect(root.querySelector('dialog')?.textContent).toContain('Selected');
  expect(root.querySelector('dialog')?.textContent).not.toContain('Private');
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
  reopened.detectChanges();
  const opened: HTMLElement = reopened.nativeElement;
  opened.querySelector<HTMLButtonElement>('.profile')!.click();
  reopened.detectChanges();
  expect(opened.querySelector<HTMLInputElement>('[name=displayName]')?.value).toBe('Private');
  expect(opened.querySelectorAll('.privacy input:checked')).toHaveLength(2);
  expect(opened.querySelector('aside')?.textContent).not.toContain('Private');
});

it('sends dates at the validated precision and preserves whitespace in prose', () => {
  const { click, type, http } = demo(false);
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
  const { click, type, root, http, view } = demo(false);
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
