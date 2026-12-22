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

it.each([
  ['editor', 204, 'My resumes'],
  ['admin', 204, 'Administration'],
  ['editor', 401, 'Access restricted'],
  ['admin', 403, 'Access restricted'],
  ['editor', 503, 'Access restricted'],
  ['admin', 200, 'Access restricted'],
] as const)('checks %s access before rendering for status %i', async (page, status, heading) => {
  const harness = await RouterTestingHarness.create();
  const navigation = harness.navigateByUrl(page === 'editor' ? '/editor' : '/');
  const http = TestBed.inject(HttpTestingController);
  const request = await vi.waitFor(() =>
    http.expectOne({ url: '/v1/access/' + page, method: 'GET' }),
  );
  expect(harness.routeNativeElement).toBeNull();
  request.flush(status === 200 ? '<html></html>' : null, { status, statusText: 'Test' });
  await navigation;
  const root = harness.routeNativeElement!;
  await vi.waitFor(() => {
    harness.detectChanges();
    expect(root.querySelector('h1')?.textContent).toBe(heading);
  });
  if (page === 'editor' && status === 204) {
    expect(root.querySelector('app-editor')).not.toBeNull();
  } else {
    expect(root.querySelector('app-editor')).toBeNull();
    expect(root.querySelector('a')?.getAttribute('href')).toBe('/');
  }
});
