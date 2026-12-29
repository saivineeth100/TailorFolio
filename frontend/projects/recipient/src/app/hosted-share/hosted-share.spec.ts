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
  const url = path + '/measurement';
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
  http.expectOne({ method: 'GET', url }).flush(null, { status: 404, statusText: 'Not Found' });
  harness.detectChanges();
  expect(harness.routeNativeElement?.querySelector('aside')).toBeNull();

  document.dispatchEvent(new Event('visibilitychange'));
  http.expectOne(path).flush(null, { status: 404, statusText: 'Not Found' });
  harness.detectChanges();
  expect(harness.routeNativeElement?.textContent).toContain('This share is unavailable.');
  expect(harness.routeNativeElement?.querySelector('tf-document-preview')).toBeNull();
  http.verify();
});

it('retains a declined choice when the current share is revalidated', async () => {
  const reference = 'b'.repeat(64);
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
  const bundle = {
    formatVersion: 1,
    document: {
      root: { handle: 'root', role: 'Document', style: {}, children: [] },
      page: {},
      destinations: [],
    },
  };
  http.expectOne(path).flush(bundle);
  harness.detectChanges();
  http.expectOne(path + '/measurement').flush({
    notice: 'Allow optional measurement.',
    challenge: 'example',
    expiresAt: '2099-01-01T00:00:00Z',
  });
  harness.detectChanges();
  harness.routeNativeElement?.querySelector('aside button')?.dispatchEvent(new Event('click'));
  harness.detectChanges();
  expect(harness.routeNativeElement?.textContent).toContain('off for this visit');

  document.dispatchEvent(new Event('visibilitychange'));
  harness.detectChanges();
  expect(
    harness.routeNativeElement?.querySelector('app-measurement-choice')?.hasAttribute('hidden'),
  ).toBe(true);
  http.expectOne(path).flush(bundle);
  harness.detectChanges();
  expect(harness.routeNativeElement?.textContent).toContain('off for this visit');
  http.verify();
});
