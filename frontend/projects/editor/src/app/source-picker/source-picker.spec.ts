import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Account } from 'core';
import { SourcePicker } from './source-picker';
import type { DraftReference } from '../fork-editor/draft-api';
import { draftSelections, match, sources } from './sources';
import { mergeTerms, readEvidence, type Vocabulary } from './context';
import type { Entry } from '../profile-forms/records';

const first = crypto.randomUUID(),
  second = crypto.randomUUID(),
  term = crypto.randomUUID();
const entries: Entry[] = [first, second].map((id, i) => ({
  id,
  version: 1,
  kind: 'Achievement',
  fields: { text: 'Bullet ' + i, notes: 'secret', result: 'hidden' },
  policies: {
    text: { visibility: 'Eligible', manualOnly: true },
    result: { visibility: 'Hidden', manualOnly: false },
  },
}));
const vocabulary: Vocabulary = {
  terms: [{ id: term, name: 'PostgreSQL', aliases: ['Postgres database'] }],
  tags: [{ record: first, term, approval: 'Confirmed' }],
};
it('matches approved aliases and untagged descriptions while keeping bullets independent', () => {
  const rows = sources(entries, [], vocabulary);
  expect(match(rows[0], 'database')).toContain('Alias');
  expect(match(rows[1], 'database')).toBe('');
  expect(match(rows[1], 'bullet')).toBe('Profile text');
  expect(match(rows[0], 'secret')).toBe('');
  expect(rows[0].manual).toBe(true);
  expect(draftSelections(rows)).toEqual([
    { record: first, version: 1, fields: ['text'] },
    { record: second, version: 1, fields: ['text'] },
  ]);
  const selected = draftSelections(rows.slice(1));
  expect(selected).toEqual([{ record: second, version: 1, fields: ['text'] }]);
  expect(JSON.stringify(selected)).not.toMatch(/secret|hidden|PostgreSQL|Bullet 0/);
  expect(() => readEvidence([{ version: 1, value: { record: first } }])).toThrow();
});
it('merges duplicate links once and keeps the retired term searchable', () => {
  const to = crypto.randomUUID();
  const result = mergeTerms(
    {
      terms: [...vocabulary.terms, { id: to, name: 'SQL', aliases: [] }],
      tags: [...vocabulary.tags, { record: first, term: to, approval: 'Entered' }],
    },
    term,
    to,
  );
  expect(result.tags).toHaveLength(1);
  expect(result.terms[0].aliases).toContain('PostgreSQL');
});
it('previews before applying, preserves job retry identity and honors both exclusion scopes', () => {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const http = TestBed.inject(HttpTestingController);
  TestBed.inject(Account).check('editor').subscribe();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'owner', roles: ['User'] });
  const fixture = TestBed.createComponent(SourcePicker);
  fixture.componentRef.setInput('workspace', 'w');
  fixture.componentRef.setInput('entries', entries);
  const root: HTMLElement = fixture.nativeElement;
  const change = () => fixture.detectChanges();
  function click(name: string) {
    const button = Array.from(root.querySelectorAll('button')).find(
      (b) => b.textContent?.trim() === name,
    );
    if (!button || button.disabled) throw Error(name);
    button.click();
    change();
  }
  const path = '/v1/workspaces/w/context/';
  function post(route: string) {
    http.expectOne('/v1/auth/csrf').flush({ token: 'sample' });
    const req = http.expectOne({ method: 'POST', url: path + route });
    expect(req.request.headers.get('X-CSRF-TOKEN')).toBe('sample');
    return req;
  }
  change();
  http.expectOne(path + 'jobs').flush([]);
  http.expectOne(path + 'vocabulary').flush({ version: 1, value: vocabulary });
  http.expectOne(path + 'evidence').flush([
    {
      version: 1,
      value: { record: first, roles: [], projects: [], setting: 'PaidWork', excluded: true },
    },
  ]);
  change();
  expect(root.textContent).toContain('1 of 2');
  const role = root.querySelector<HTMLInputElement>('[formControlName=role]')!;
  role.value = 'Engineer';
  role.dispatchEvent(new Event('input'));
  change();
  root.querySelectorAll<HTMLInputElement>('article input')[3].click();
  change();
  click('Save private job');
  const failed = post('jobs');
  expect(failed.request.body.value.excludedRecords).toEqual([second]);
  failed.flush(null, { status: 503, statusText: 'Offline' });
  change();
  click('Save private job');
  const retry = post('jobs');
  expect(retry.request.body).toEqual(failed.request.body);
  retry.flush({ version: 1 });
  change();
  click('Preview undo');
  http.expectOne(path + 'preview-undo').flush({ version: 1, affected: [first] });
  change();
  expect(root.textContent).toContain('1 affected records');
  click('Apply to master');
  post('undo').flush({ version: 2 });
  http.expectOne(path + 'vocabulary').flush({ version: 2, value: { tags: [], terms: [] } });
  change();
  const name = root.querySelector<HTMLInputElement>('[data-source-tags] input')!;
  name.value = 'Database';
  name.dispatchEvent(new Event('input'));
  change();
  for (const checkbox of root.querySelectorAll<HTMLInputElement>(
    '[data-source-tags] input[type=checkbox]',
  ))
    checkbox.click();
  change();
  click('Preview tag changes');
  const proposed = post('preview');
  expect(proposed.request.body.tags.map((tag: { record: string }) => tag.record)).toEqual([
    first,
    second,
  ]);
  proposed.flush({ version: 2, affected: [first, second] });
  change();
  expect(root.textContent).toContain('2 affected records');
  click('Apply to master');
  const apply = post('apply');
  expect(apply.request.body.value).toEqual(proposed.request.body);
  expect(apply.request.body.expectedVersion).toBe(2);
  apply.flush({ version: 3 });
  http.expectOne(path + 'vocabulary').flush({ version: 3, value: proposed.request.body });
  change();
  const output: DraftReference[] = [];
  fixture.componentInstance.create.subscribe((value) => output.push(value));
  click('Create draft');
  const create = () => {
    http.expectOne('/v1/auth/csrf').flush({ token: 'sample' });
    return http.expectOne({ method: 'POST', url: '/v1/workspaces/w/resumes' });
  };
  const request = create();
  expect(root.querySelector('header .primary')?.textContent?.trim()).toBe('Creating...');
  expect(root.textContent).not.toContain('Retry creation');
  expect(request.request.body).toMatchObject({
    selections: [],
    title: 'Engineer',
    expectedApplicationVersion: 1,
  });
  request.flush(null, { status: 503, statusText: 'Offline' });
  change();
  click('Retry creation');
  const retryDraft = create();
  expect(retryDraft.request.body).toEqual(request.request.body);
  const saved = { id: request.request.body.requestId, version: 1 };
  retryDraft.flush(saved);
  expect(output).toEqual([saved]);
  http.verify();
});

it('creates separate manual blocks without silently importing selected profile entries', () => {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const http = TestBed.inject(HttpTestingController);
  TestBed.inject(Account).check('editor').subscribe();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'owner', roles: ['User'] });
  const fixture = TestBed.createComponent(SourcePicker);
  fixture.componentRef.setInput('workspace', 'w');
  fixture.componentRef.setInput('entries', entries);
  const root: HTMLElement = fixture.nativeElement;
  fixture.detectChanges();
  const path = '/v1/workspaces/w/context/';
  http.expectOne(path + 'jobs').flush([]);
  http.expectOne(path + 'vocabulary').flush({ version: 1, value: vocabulary });
  http.expectOne(path + 'evidence').flush([]);
  fixture.detectChanges();
  expect(root.textContent).toContain('2 of 2');
  root.querySelector<HTMLInputElement>('input[type=radio]')?.click();
  fixture.detectChanges();
  const fill = (selector: string, text: string) => {
    const field = root.querySelector<HTMLInputElement | HTMLTextAreaElement>(selector);
    if (!field) throw Error(selector);
    field.value = text;
    field.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  };
  fill('#general-resume-title', 'Manual resume');
  const create = root.querySelector<HTMLButtonElement>('header .primary');
  expect(create?.disabled).toBe(true);
  fill('#block-0', 'First entry');
  root.querySelector<HTMLButtonElement>('.add-block')?.click();
  fixture.detectChanges();
  fill('#block-1', 'Second entry');
  create?.click();
  http.expectOne('/v1/auth/csrf').flush({ token: 'sample' });
  const request = http.expectOne('/v1/workspaces/w/resumes');
  expect(request.request.body).toMatchObject({
    title: 'Manual resume',
    application: null,
    selections: [],
    originalText: ['First entry', 'Second entry'],
  });
  request.flush({ id: crypto.randomUUID(), version: 1 });
  http.verify();
});
