import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';
import { appConfig } from '../app.config';

it('checks current admin membership on a users bookmark before any account list request', async () => {
  TestBed.configureTestingModule({
    providers: [...appConfig.providers, provideHttpClientTesting()],
  });
  const http = TestBed.inject(HttpTestingController);
  const harness = await RouterTestingHarness.create();
  const navigating = harness.navigateByUrl('/admin/users');
  const access = await vi.waitFor(() => http.expectOne('/v1/access/admin'));
  access.flush(null, { status: 204, statusText: 'OK' });
  http.expectNone('/v1/admin/users');
  http.expectOne('/v1/auth/session').flush({ userId: 'u', roles: ['User'] });
  await navigating;
  expect(harness.routeNativeElement?.textContent).toContain('Access restricted');
  http.verify();
});
