import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Homepage } from './homepage';

function openResume() {
  TestBed.configureTestingModule({
    providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
  });
  const view = TestBed.createComponent(Homepage);
  view.detectChanges();
  return {
    view,
    page: view.nativeElement as HTMLElement,
    request: TestBed.inject(HttpTestingController).expectOne('/v1/public/resume'),
  };
}

it('renders the published recipient bundle without owner controls', async () => {
  const { view, page, request } = openResume();
  request.flush({
    formatVersion: 1,
    document: {
      root: {
        handle: 'page',
        role: 'Document',
        style: {},
        children: [
          {
            handle: 'name',
            role: 'Heading',
            level: 1,
            text: 'Published name',
            style: {},
            children: [],
          },
          {
            handle: 'link',
            role: 'Link',
            link: 'project',
            text: 'Project',
            style: {},
            children: [],
          },
        ],
      },
      page: {},
      destinations: [{ handle: 'project', destination: 'https://example.com/' }],
    },
  });
  view.detectChanges();
  expect(
    page.querySelector('tf-document-preview.paper-layout.fit-paper .print-pages'),
  ).toBeTruthy();
  expect(page.querySelector('[aria-level="1"]')?.textContent?.trim()).toBe('Published name');
  // The test DOM cannot measure pages. Visitors must still get a visible, usable document.
  await vi.waitFor(() => {
    view.detectChanges();
    expect(page.querySelector('.static-paper:not([inert]) [aria-level="1"]')).toBeTruthy();
  });
  expect(page.querySelector('a[href="https://example.com/"]')).toBeTruthy();
  expect(page.querySelector('main input,main button,main textarea,main select')).toBeNull();
  expect(page.querySelector('header a')?.getAttribute('href')).toBe('/admin/editor');
  expect(page.querySelector('header button')?.textContent?.trim()).toBe('Reading view');
});

it('shows no publication after withdrawal', () => {
  const { view, page, request } = openResume();
  request.flush(null, { status: 404, statusText: 'Not Found' });
  view.detectChanges();
  expect(page.querySelector('[role="status"]')?.textContent?.trim()).toBe(
    'No resume has been published.',
  );
  expect(page.querySelector('tf-document-preview')).toBeNull();
});

it('shows an error when the publication does not contain a valid resume document', () => {
  const { view, page, request } = openResume();
  request.flush({ formatVersion: 1, document: { root: { role: 'Document' } } });
  view.detectChanges();
  expect(page.querySelector('[role="status"]')?.textContent?.trim()).toBe(
    'Could not load the published resume.',
  );
  expect(page.querySelector('tf-document-preview')).toBeNull();
});

it('retries a temporary error without requesting a private session', () => {
  const { view, page, request } = openResume();
  request.flush(null, { status: 503, statusText: 'Unavailable' });
  view.detectChanges();
  const retry = page.querySelector('main button');
  expect(retry?.textContent?.trim()).toBe('Retry');
  if (retry instanceof HTMLButtonElement) retry.click();
  view.detectChanges();
  expect(page.querySelector('main button')).toBeNull();
  const http = TestBed.inject(HttpTestingController);
  http.expectOne('/v1/public/resume').flush(null, { status: 404, statusText: 'Not Found' });
  view.detectChanges();
  expect(page.querySelector('main button')).toBeNull();
  http.verify();
});
