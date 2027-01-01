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

it('opens in reading view and prints from the header without a view switch', () => {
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
  expect(page.querySelector('.print-source.paper-layout .print-pages')).toBeTruthy();
  expect(page.querySelector('.reading [aria-level="1"]')?.textContent?.trim()).toBe(
    'Published name',
  );
  expect(page.querySelector('.reading a[href="https://example.com/"]')).toBeTruthy();
  expect(page.querySelector('header a')?.getAttribute('href')).toBe('/admin/editor');
  const print = vi.spyOn(window, 'print').mockImplementation(() => undefined);
  const button = page.querySelector('header button');
  expect(button?.textContent?.trim()).toBe('Print resume');
  if (button instanceof HTMLButtonElement) button.click();
  expect(print).toHaveBeenCalledOnce();
  print.mockRestore();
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
