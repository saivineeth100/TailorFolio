import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { Account } from './account';

beforeEach(() =>
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] }),
);
afterEach(() => TestBed.inject(HttpTestingController).verify());

it('rejects malformed antiforgery data before posting credentials', async () => {
  const attempt = firstValueFrom(TestBed.inject(Account).authenticate('login', {}));
  TestBed.inject(HttpTestingController).expectOne('/v1/auth/csrf').flush({ token: 4 });
  await expect(attempt).rejects.toThrow('Missing security token');
});
it('stops private requests on session expiry and blocks role reads', async () => {
  const api = TestBed.inject(Account);
  const http = TestBed.inject(HttpTestingController);
  api.check('users').subscribe();
  http.expectOne('/v1/access/admin').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'admin', roles: ['Admin'] });
  api.users().subscribe();
  const list = http.expectOne('/v1/admin/users');
  api.heartbeat().subscribe();
  http.expectOne('/v1/auth/session').flush(null, { status: 401, statusText: 'Expired' });
  expect(list.cancelled).toBe(true);
  expect(api.session().page).toBe('login');
  await expect(firstValueFrom(api.users())).rejects.toThrow('Access required');
});

it('rejects a profile page from a changed session and an unrelated save receipt', async () => {
  const account = TestBed.inject(Account);
  const http = TestBed.inject(HttpTestingController);
  account.check('editor').subscribe();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'first', roles: ['User'] });
  const page = firstValueFrom(account.profilePage('w'));
  http.expectOne('/v1/workspaces/w/profile').flush({ ownerId: 'second', entries: [], next: null });
  await expect(page).rejects.toThrow('Invalid profile page');
  const save = firstValueFrom(
    account.saveProfile('w', { id: 'one', expectedVersion: 2, requestId: 'key' }),
  );
  http.expectOne('/v1/auth/csrf').flush({ token: 'sample' });
  http.expectOne('/v1/workspaces/w/profile').flush({ id: 'two', version: 3 });
  await expect(save).rejects.toThrow('Unconfirmed save');
});

it('protects a revision rename and scopes it to the selected draft', async () => {
  const account = TestBed.inject(Account);
  const http = TestBed.inject(HttpTestingController);
  account.check('editor').subscribe();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'first', roles: ['User'] });
  const body = { expectedName: null, name: 'Interview' };
  const saved = firstValueFrom(
    account.reviewSharing('w', 'draft', 'rename-revision', 'frozen', body),
  );
  http.expectOne('/v1/auth/csrf').flush({ token: 'fixture' });
  const request = http.expectOne('/v1/workspaces/w/resumes/draft/revisions/frozen/name');
  expect(request.request.headers.get('X-CSRF-TOKEN')).toBe('fixture');
  expect(request.request.body).toEqual(body);
  request.flush({ name: 'Interview' });
  expect(await saved).toEqual({ name: 'Interview' });
});

it('keeps the revision when requesting another page of shares', async () => {
  const account = TestBed.inject(Account);
  const http = TestBed.inject(HttpTestingController);
  account.check('editor').subscribe();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'first', roles: ['User'] });
  const page = firstValueFrom(
    account.reviewSharing('w', 'draft', 'shares', 'frozen', undefined, undefined, 'last'),
  );
  http.expectOne('/v1/workspaces/w/distributions?revision=frozen&after=last').flush([]);
  expect(await page).toEqual([]);
  await expect(
    firstValueFrom(
      account.reviewSharing('w', 'draft', 'shares', 'frozen', undefined, undefined, '../'),
    ),
  ).rejects.toThrow('Invalid share cursor');
});

it('validates target IDs and uses antiforgery for delivery control writes', async () => {
  const account = TestBed.inject(Account);
  const http = TestBed.inject(HttpTestingController);
  account.check('editor').subscribe();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'first', roles: ['User'] });

  const status = firstValueFrom(account.deliveryControls('w', 'copy', 'measurement'));
  http.expectOne({ method: 'GET', url: '/v1/workspaces/w/distributions/copy/measurement' }).flush({
    status: 'Off',
  });
  expect(await status).toEqual({ status: 'Off' });

  await expect(
    firstValueFrom(account.deliveryControls('w', 'copy', 'disable-link', '../')),
  ).rejects.toThrow('Invalid link occurrence');
  const disable = firstValueFrom(
    account.deliveryControls('w', 'copy', 'disable-link', 'occurrence'),
  );
  http.expectOne('/v1/auth/csrf').flush({ token: 'sample' });
  const request = http.expectOne({
    method: 'DELETE',
    url: '/v1/workspaces/w/distributions/copy/links/occurrence',
  });
  expect(request.request.headers.get('X-CSRF-TOKEN')).toBe('sample');
  request.flush(null, { status: 204, statusText: 'OK' });
  await disable;
});

it('rechecks access without interrupting saves and locks on a different identity', () => {
  const api = TestBed.inject(Account);
  const http = TestBed.inject(HttpTestingController);
  api.check('editor').subscribe();
  const access = () =>
    http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  const session = (userId: string) =>
    http.expectOne('/v1/auth/session').flush({ userId, roles: ['User'] });
  access();
  session('owner');
  api.saveProfile('w', { id: 'one', expectedVersion: 2, requestId: 'key' }).subscribe();
  const pending = http.expectOne('/v1/auth/csrf');
  api.heartbeat(true).subscribe();
  access();
  session('owner');
  expect(pending.cancelled).toBe(false);
  api.heartbeat(true).subscribe();
  access();
  session('other');
  expect(pending.cancelled).toBe(true);
  expect(api.session().page).toBe('forbidden');
});

it('waits for PDF staging without extending other requests or surviving session expiry', async () => {
  const account = TestBed.inject(Account);
  const http = TestBed.inject(HttpTestingController);
  account.check('editor').subscribe();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'first', roles: ['User'] });
  const render = () => {
    const result = firstValueFrom(account.reviewSharing('w', 'draft', 'render', 'copy'));
    http.expectOne('/v1/auth/csrf').flush({ token: 'example' });
    const request = http.expectOne('/v1/workspaces/w/distributions/copy/pdf');
    expect(request.request.headers.get('X-CSRF-TOKEN')).toBe('example');
    return { request, result };
  };

  vi.useFakeTimers();
  try {
    const slow = render();
    const ordinary = firstValueFrom(account.reviewSharing('w', 'draft', 'history'));
    const history = http.expectOne('/v1/workspaces/w/resumes/draft/revisions');
    vi.advanceTimersByTime(30_000);
    await expect(ordinary).rejects.toMatchObject({ name: 'TimeoutError' });
    expect(history.cancelled).toBe(true);
    expect(slow.request.cancelled).toBe(false);
    slow.request.flush(null, { status: 204, statusText: 'OK' });
    await expect(slow.result).resolves.toBeNull();

    const expired = render();
    account.suspend();
    expect(expired.request.cancelled).toBe(true);
    await expect(expired.result).rejects.toMatchObject({ name: 'EmptyError' });
  } finally {
    vi.useRealTimers();
  }
});

it('selects a workspace membership without inheriting the personal owner role', async () => {
  const api = TestBed.inject(Account);
  const http = TestBed.inject(HttpTestingController);
  const path = location.href;
  try {
    history.replaceState(null, '', '?workspace=team');
    api.check('editor').subscribe();
    http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
    http.expectOne('/v1/auth/session').flush({ userId: 'first', roles: ['User'] });
    const loading = firstValueFrom(api.workspace());
    http.expectOne('/v1/workspaces/current').flush({
      id: 'personal',
      spaces: [
        { id: 'personal', name: 'My space', role: 'Admin', owned: true },
        { id: 'team', name: 'Studio', role: 'Reviewer', owned: false },
      ],
    });
    expect(await loading).toBe('team');
    expect(api.canEdit()).toBe(false);
    expect(api.canApprove()).toBe(true);
    const listing = firstValueFrom(api.versions('team', false));
    http.expectOne('/v1/workspaces/team/library?sharing=false').flush([{ id: 'bad' }]);
    await expect(listing).rejects.toThrow('Invalid revision list');
    api.heartbeat().subscribe();
    http.expectOne('/v1/auth/session').flush({ userId: 'first', roles: ['User'] });
    http.expectOne('/v1/workspaces/current').flush({ id: 'personal', spaces: [] });
    expect(api.session().page).toBe('forbidden');
  } finally {
    history.replaceState(null, '', path);
  }
});

it('replaces the base rights for one draft and rejects changed overrides on heartbeat', async () => {
  const api = TestBed.inject(Account);
  const http = TestBed.inject(HttpTestingController);
  api.check('editor').subscribe();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  const session = { userId: 'first', roles: ['User'] };
  http.expectOne('/v1/auth/session').flush(session);
  const space = {
    id: 'team',
    name: 'Studio',
    owned: false,
    role: 'Writer',
    access: { rights: ['Edit'], overrides: { target: ['Share', 'Approve'] } },
  };
  const loading = firstValueFrom(api.workspace());
  http.expectOne('/v1/workspaces/current').flush({ id: 'team', spaces: [space] });
  expect(await loading).toBe('team');
  expect(api.canEdit('target')).toBe(false);
  expect(api.canShare('target')).toBe(true);
  expect(api.canApprove('target')).toBe(true);
  expect(api.canEdit('other')).toBe(true);
  expect(api.canShare('other')).toBe(false);
  api.heartbeat().subscribe();
  http.expectOne('/v1/auth/session').flush(session);
  http
    .expectOne('/v1/workspaces/current')
    .flush({ id: 'team', spaces: [{ ...space, access: { rights: ['Edit'], overrides: {} } }] });
  expect(api.session().page).toBe('forbidden');
});

it('accepts delegated audit access without granting account management', () => {
  const api = TestBed.inject(Account);
  const http = TestBed.inject(HttpTestingController);
  api.check('users').subscribe();
  http.expectOne('/v1/access/admin').flush(null, { status: 204, statusText: 'OK' });
  http
    .expectOne('/v1/auth/session')
    .flush({ userId: 'first', roles: ['User'], siteRights: ['Audit'] });
  expect(api.session().page).toBe('users');
  expect(api.hasSite('Audit')).toBe(true);
  expect(api.hasSite('ManageUsers')).toBe(false);
  expect(api.siteAdmin()).toBe(false);
});
