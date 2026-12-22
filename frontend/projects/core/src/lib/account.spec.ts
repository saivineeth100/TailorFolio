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
