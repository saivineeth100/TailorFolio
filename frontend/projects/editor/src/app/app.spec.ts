import { onTestFinished } from 'vitest';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Account } from 'core';
import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { fork, master, project } from './workflow';
import { examples, sampleProfile } from './sample-profile';
import { sampleResume } from 'resume-components';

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
  http.expectOne('/v1/workspaces/w/resumes').flush({ drafts: [], next: null });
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
  click('.NET SDK Developer');
  expect(root.querySelector('[role=status]')?.textContent).toContain('Draft #1 only');
  type('textarea', 'Local wording');
  click('Projects');
  type('textarea', 'Local project');
  expect(root.querySelector('.preview')?.textContent).toContain('Local project');
  compare();
  click('Reset to original');
  expect(root.querySelector('textarea')?.value).toBe(sampleProfile.selection.values.project);
  click('My resumes');
  click('FinTech Systems Architect');
  expect(root.querySelector('textarea')?.value).toBe(examples[1].edits.summary);
  click('My resumes');
  click('Master profile');
  expect(root.querySelector('textarea')?.value).toBe(sampleProfile.selection.values.summary);
  type('textarea', 'New source');
  click('My resumes');
  click('.NET SDK Developer');
  expect(root.querySelector('textarea')?.value).toBe('Local wording');
  compare();
  expect(root.querySelector('details')?.textContent).toContain(
    sampleProfile.selection.values.summary,
  );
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
it('creates from incomplete data without exposing notes or job instructions', () => {
  const { root, click, type, http, view } = demo();
  expect(root.querySelector('.notice')?.textContent).toContain('Choose Start empty');
  click('Start empty');
  click('Clear and start');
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
  type('input', 'Intern');
  type('[formControlName=description]', 'Private job');
  click('Create draft');
  const { id, snapshot } = finishDraft(http, record, 'displayName', 'Student');
  view.detectChanges();
  http.expectOne('/v1/workspaces/w/resumes/' + id).flush(snapshot);
  view.detectChanges();
  http.expectOne('/v1/workspaces/w/design-studio/drafts/' + id).flush(null, {
    status: 503,
    statusText: 'Offline',
  });
  const design = root.querySelector<HTMLButtonElement>('[data-open-design]');
  expect(design?.textContent?.trim()).toBe('Design studio');
  expect(design?.disabled).toBe(false);
  const page = root.querySelector('.preview tf-resume-page');
  expect(page?.querySelector('h1')?.textContent).toBe('Student');
  expect(page?.querySelector('h2')).toBeNull();
  expect(page?.textContent).not.toMatch(/Owner only|Private job|TallyConnector/);
});
it('seeds the editor with the public profile fields in order', () => {
  const resume = sampleResume();
  const initial = project(sampleProfile);
  expect(initial.name).toBe(resume.name);
  expect(initial.recordSections?.map(({ records }) => records.map(({ fields }) => fields))).toEqual(
    resume.recordSections?.map(({ records }) => records.map(({ fields }) => fields)),
  );
});

it('keeps the accepted version and edits when projecting a copy after profile changes', () => {
  const copy = fork(examples[0], 3, 'Copy', 'Employer', 'Internal description');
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
  expect(projected).toEqual(project(sampleProfile, examples[0]));
  expect(projected.name).toBe(sampleProfile.selection.values.name);
  const records = projected.recordSections?.flatMap((section) => section.records);
  expect(records?.find((item) => item.kind === 'About')?.fields['summary']).toBe(
    examples[0].edits.summary,
  );
  expect(records?.find((item) => item.kind === 'Project')?.fields['overview']).toBe(
    examples[0].edits.project,
  );
  expect(records?.find((item) => item.kind === 'Achievement')?.fields['text']).toBe(
    examples[0].edits.achievement,
  );
  expect(records?.find((item) => item.kind === 'Education')?.fields['credential']).toBe(
    sampleProfile.selection.values.education,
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

it('uses the record renderer in both previews and keeps credential wording read only', () => {
  const { root, click } = demo();
  click('.NET SDK Developer');
  click('Education');
  const field = root.querySelector('textarea')!;
  expect(field.readOnly).toBe(true);
  expect(field.value).toBe('CA IPCC & 3-Year Audit Articleship');
  for (const preview of root.querySelectorAll('.preview, dialog')) {
    expect(
      Array.from(preview.querySelectorAll('tf-record-block h3'), (heading) => heading.textContent),
    ).toContain(field.value);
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
  const { id, snapshot } = finishDraft(http, body.id, 'summary', 'Selected');
  view.detectChanges();
  http.expectOne('/v1/workspaces/w/resumes/' + id).flush(snapshot);
  view.detectChanges();
  http.expectOne('/v1/workspaces/w/design-studio/drafts/' + id).flush(null, {
    status: 503,
    statusText: 'Offline',
  });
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
  (reopened.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.cards .card')?.click();
  reopened.detectChanges();
  http.expectOne('/v1/workspaces/w/resumes/' + id).flush(snapshot);
  reopened.detectChanges();
  http.expectOne('/v1/workspaces/w/design-studio/drafts/' + id).flush(null, {
    status: 503,
    statusText: 'Offline',
  });
  expect((reopened.nativeElement as HTMLElement).querySelector('.preview')?.textContent).toContain(
    'Selected',
  );
  (reopened.nativeElement as HTMLElement)
    .querySelector<HTMLButtonElement>('.toolbar button')
    ?.click();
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
