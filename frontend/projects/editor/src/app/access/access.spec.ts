import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';
import { appConfig } from '../app.config';

beforeEach(() => {
  TestBed.configureTestingModule({
    providers: [...appConfig.providers, provideHttpClientTesting()],
  });
});

afterEach(() => TestBed.inject(HttpTestingController).verify());

async function loadProfile(http: HttpTestingController, ownerId = 'owner') {
  (await vi.waitFor(() => http.expectOne('/v1/workspaces/current'), { timeout: 5000 })).flush({
    id: 'workspace',
  });
  http.expectOne('/v1/workspaces/workspace/profile').flush({ ownerId, entries: [], next: null });
  http.expectOne('/v1/workspaces/workspace/resumes').flush({ drafts: [], next: null });
}

it.each([
  ['editor', 204, 'My resumes'],
  ['admin', 204, 'Administration'],
  ['editor', 401, 'Sign in'],
  ['admin', 403, 'Access restricted'],
  ['editor', 503, 'Access restricted'],
  ['admin', 200, 'Access restricted'],
] as const)('checks %s access before rendering for status %i', async (page, status, heading) => {
  const harness = await RouterTestingHarness.create();
  const navigation = harness.navigateByUrl(page === 'editor' ? '/admin/editor' : '/admin');
  const http = TestBed.inject(HttpTestingController);
  const request = await vi.waitFor(() =>
    http.expectOne({ url: '/v1/access/' + page, method: 'GET' }),
  );
  expect(harness.routeNativeElement).toBeNull();
  request.flush(status === 200 ? '<html></html>' : null, { status, statusText: 'Test' });
  if (status === 204)
    http
      .expectOne('/v1/auth/session')
      .flush({ userId: 'owner', roles: [page === 'editor' ? 'User' : 'Admin'] });
  await navigation;
  if (page === 'editor' && status === 204) await loadProfile(http);
  const root = harness.routeNativeElement!;
  await vi.waitFor(() => {
    harness.detectChanges();
    expect(root.querySelector('h1')?.textContent).toBe(heading);
    if (status === 401) expect(document.activeElement).not.toBe(root.querySelector('h1'));
  });
  if (page === 'editor' && status === 204) {
    expect(root.querySelector('app-editor')).not.toBeNull();
    const header = root.querySelector('.workspace-bar')!;
    const actions = Array.from(header.querySelectorAll('button'), (button) =>
      button.textContent.trim(),
    );
    expect(
      header.querySelector('a[href="/admin/editor?view=workspaces"]')?.textContent.trim(),
    ).toBe('Workspaces');
    expect(actions).toContain('Print settings');
    expect(actions).toContain('Sign out');
    expect(actions).not.toContain('Administration');
  } else {
    expect(root.querySelector('app-editor')).toBeNull();
    expect(root.querySelector('a[href="/"]')?.textContent).toContain('View public resume');
    expect(root.textContent).not.toContain('Print settings');
  }
});

it('posts the entered credentials with an antiforgery token and keeps denied content hidden', async () => {
  const harness = await RouterTestingHarness.create();
  const navigation = harness.navigateByUrl('/admin/editor');
  const http = TestBed.inject(HttpTestingController);
  const check = await vi.waitFor(() => http.expectOne('/v1/access/editor'));
  check.flush(null, { status: 401, statusText: 'Unauthorized' });
  await navigation;
  const root = harness.routeNativeElement!;
  root.querySelector<HTMLInputElement>('input[type=email]')!.value = 'test@example.org';
  const password = root.querySelector<HTMLInputElement>('input[type=password]')!;
  password.value = 'synthetic';
  root.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
  http.expectOne('/v1/auth/csrf').flush({ token: 'fixture' });
  const login = http.expectOne({ url: '/v1/auth/login', method: 'POST' });
  expect(login.request.headers.get('X-CSRF-TOKEN')).toBe('fixture');
  expect(login.request.body).toEqual({ email: 'test@example.org', password: 'synthetic' });
  login.flush(null, { status: 401, statusText: 'Unauthorized' });
  harness.detectChanges();
  expect(root.querySelector('[role=alert]')?.textContent).toContain('Check');
  expect(password.value).toBe('');
  expect(root.querySelector('app-editor')).toBeNull();
});

it('keeps an expired edit detached until the same account returns and drops it on a switch', async () => {
  const harness = await RouterTestingHarness.create();
  const http = TestBed.inject(HttpTestingController);
  const navigation = harness.navigateByUrl('/admin/editor');
  const access = await vi.waitFor(() => http.expectOne('/v1/access/editor'));
  function approve(userId: string) {
    http.expectOne('/v1/auth/session').flush({ userId, roles: ['User'] });
  }
  access.flush(null, { status: 204, statusText: 'OK' });
  approve('owner');
  await navigation;
  const root = harness.routeNativeElement!;
  await vi.waitFor(() => {
    harness.detectChanges();
    expect(root.querySelector('app-editor')).toBeTruthy();
  });
  await loadProfile(http);
  harness.detectChanges();
  Array.from(root.querySelectorAll('button'))
    .find((button) => button.textContent.trim() === 'Master profile')!
    .click();
  harness.detectChanges();
  const name = root.querySelector<HTMLInputElement>('input')!;
  name.value = 'In progress';
  name.dispatchEvent(new Event('input'));
  name.focus();
  harness.detectChanges();
  // Normal tab switches keep the working editor and focus mounted during verification.
  const hidden = vi.spyOn(document, 'hidden', 'get');
  hidden.mockReturnValue(true);
  document.dispatchEvent(new Event('visibilitychange'));
  harness.detectChanges();
  hidden.mockReturnValue(false);
  document.dispatchEvent(new Event('visibilitychange'));
  harness.detectChanges();
  expect(root.querySelector('input')).toBe(name);
  expect(root.querySelector('.session-progress')).toBeTruthy();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  approve('owner');
  harness.detectChanges();
  expect(root.querySelector('.session-progress')).toBeNull();
  expect(document.activeElement).toBe(name);
  hidden.mockRestore();
  const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
  Array.from(root.querySelectorAll('button'))
    .find((b) => b.textContent.includes('Sign out'))!
    .click();
  expect(confirm).toHaveBeenCalledOnce();
  confirm.mockRestore();
  expect(root.querySelector('app-profile-forms')).toBeTruthy();
  function expire() {
    window.dispatchEvent(new PageTransitionEvent('pagehide'));
    harness.detectChanges();
    expect(root.querySelector('app-editor')).toBeNull();
    window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true }));
    http.expectOne('/v1/access/editor').flush(null, { status: 401, statusText: 'expired' });
    harness.detectChanges();
    expect(root.querySelector('app-editor')).toBeNull();
  }
  function login(id: string) {
    root.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    http.expectOne('/v1/auth/csrf').flush({ token: 'ok' });
    http.expectOne('/v1/auth/login').flush(null, { status: 204, statusText: 'OK' });
    http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
    approve(id);
    harness.detectChanges();
  }
  expire();
  login('owner');
  expect(root.querySelector<HTMLInputElement>('input')?.value).toBe('In progress');
  expect(document.activeElement).toBe(name);
  expire();
  login('other');
  await loadProfile(http, 'other');
  await vi.waitFor(() => {
    harness.detectChanges();
    expect(root.textContent).toContain('My resumes');
  });
  expect(root.querySelector('app-fork-editor, app-profile-forms')).toBeNull();
});

it.each([
  ['Create account', 'register', 'verify-email'],
  ['Forgot password?', 'forgot-password', 'reset-password'],
])('completes %s with a single-use code', async (button, first, second) => {
  const harness = await RouterTestingHarness.create();
  const http = TestBed.inject(HttpTestingController);
  const navigation = harness.navigateByUrl('/admin/editor');
  (await vi.waitFor(() => http.expectOne('/v1/access/editor'))).flush(null, {
    status: 401,
    statusText: 'login',
  });
  await navigation;
  const root = harness.routeNativeElement!;
  Array.from(root.querySelectorAll('button'))
    .find((b) => b.textContent.includes(button))!
    .click();
  harness.detectChanges();
  function submit(action: string, status: number) {
    root.querySelector<HTMLInputElement>('input[name=email]')!.value = 'test@example.org';
    root.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    http.expectOne('/v1/auth/csrf').flush({ token: 'fixture' });
    const request = http.expectOne('/v1/auth/' + action);
    expect(request.request.body.email).toBe('test@example.org');
    if (status === 204) expect(request.request.body.code).toBe('test-code');
    request.flush(null, { status, statusText: 'ok' });
    harness.detectChanges();
  }
  submit(first, 202);
  root.querySelector<HTMLInputElement>('input[name=code]')!.value = 'test-code';
  submit(second, 204);
  expect(root.querySelector('h1')?.textContent).toBe('Sign in');
  expect(root.querySelector('input[name=code]')).toBeNull();
});
