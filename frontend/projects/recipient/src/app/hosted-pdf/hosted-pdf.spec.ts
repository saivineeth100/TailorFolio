import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { HostedPdf } from './hosted-pdf';

it('checks the share before requesting any PDF bytes', async () => {
  const reference = 'a'.repeat(64);
  TestBed.configureTestingModule({
    providers: [
      provideRouter([{ path: 'viewer/:reference', component: HostedPdf }]),
      provideHttpClient(),
      provideHttpClientTesting(),
    ],
  });
  const harness = await RouterTestingHarness.create('/viewer/' + reference);
  const http = TestBed.inject(HttpTestingController);
  http
    .expectOne('/v1/public/shares/' + reference + '/pdf')
    .flush(null, { status: 404, statusText: 'Not Found' });
  await harness.fixture.whenStable();
  harness.detectChanges();
  expect(harness.routeNativeElement?.textContent).toContain('This PDF share is unavailable.');
  expect(harness.routeNativeElement?.querySelector('canvas')?.hidden).toBe(true);
  expect(harness.routeNativeElement?.querySelector('a[href$="/download"]')).toBeNull();
  http.verify();
});
