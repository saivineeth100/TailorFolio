import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { HostedShare } from './hosted-share';

it('renders the recipient bundle and removes it after access is withdrawn', async () => {
  const reference = 'a'.repeat(64);
  TestBed.configureTestingModule({
    providers: [
      provideRouter([{ path: 'r/:reference', component: HostedShare }]),
      provideHttpClient(),
      provideHttpClientTesting(),
    ],
  });
  const harness = await RouterTestingHarness.create('/r/' + reference);
  const http = TestBed.inject(HttpTestingController);
  const path = '/v1/public/shares/' + reference;
  http.expectOne(path).flush({
    formatVersion: 1,
    document: {
      root: {
        handle: 'root',
        role: 'Document',
        style: {},
        children: [
          { handle: 'content', role: 'Text', text: 'Approved wording', style: {}, children: [] },
        ],
      },
      page: {},
      destinations: [],
    },
  });
  harness.detectChanges();
  expect(harness.routeNativeElement?.textContent).toContain('Approved wording');

  document.dispatchEvent(new Event('visibilitychange'));
  http.expectOne(path).flush(null, { status: 404, statusText: 'Not Found' });
  harness.detectChanges();
  expect(harness.routeNativeElement?.textContent).toContain('This share is unavailable.');
  expect(harness.routeNativeElement?.querySelector('tf-document-preview')).toBeNull();
  http.verify();
});
