import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Account } from 'core';
import { Users } from './users';

it('requires confirmation and handles a last-admin conflict without optimistic role changes', () => {
  TestBed.configureTestingModule({
    providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
  });
  const http = TestBed.inject(HttpTestingController);
  TestBed.inject(Account).check('users').subscribe();
  http.expectOne('/v1/access/admin').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'self', roles: ['Admin'] });
  const fixture = TestBed.createComponent(Users);
  const root: HTMLElement = fixture.nativeElement;
  const list = '/v1/admin/users';
  const user = {
    id: 'target',
    email: 'target@example.test',
    emailConfirmed: true,
    locked: false,
    roles: ['User'],
  };
  http.expectOne(list).flush([user, { ...user, id: 'self', roles: ['Admin'] }]);
  fixture.detectChanges();
  expect(root.querySelector('section:last-child button')).toBeNull();
  function click(label: string) {
    Array.from(root.querySelectorAll('button'))
      .find((b) => b.textContent.trim() === label)!
      .click();
    fixture.detectChanges();
  }
  click('Grant Admin');
  const confirmation = root.querySelector('[aria-label="Confirm role change"]');
  expect(confirmation?.textContent).toContain('target@example.test');
  expect(confirmation?.textContent).toContain('Account ID: target');
  http.expectNone('/v1/auth/csrf');
  click('Confirm');
  http.expectOne('/v1/auth/csrf').flush({ token: 'fixture' });
  const url = list + '/target/roles/Admin';
  const grant = http.expectOne({ method: 'PUT', url });
  expect(grant.request.headers.get('X-CSRF-TOKEN')).toBe('fixture');
  grant.flush(null, { status: 204, statusText: 'OK' });
  http.expectOne(list).flush([{ ...user, roles: ['Admin', 'User'] }]);
  fixture.detectChanges();
  click('Remove Admin');
  click('Confirm');
  http.expectOne('/v1/auth/csrf').flush({ token: 'fixture' });
  http.expectOne({ method: 'DELETE', url }).flush(null, { status: 409, statusText: 'Conflict' });
  fixture.detectChanges();
  expect(root.textContent).toContain('Keep at least one');
  expect(root.textContent).toContain('Remove Admin');
  http.verify();
});
