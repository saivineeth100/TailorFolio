import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Account } from 'core';
import { DraftCover } from './draft-cover';

it('renders the authorized cover and cancels a pending cover when the workspace changes', async () => {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const http = TestBed.inject(HttpTestingController);
  TestBed.inject(Account).check('editor').subscribe();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'owner', roles: ['User'] });

  const view = TestBed.createComponent(DraftCover);
  const id = crypto.randomUUID();
  view.componentRef.setInput('draft', { id, version: 1 });
  view.componentRef.setInput('workspace', 'first');
  view.detectChanges();
  const stale = http.expectOne('/v1/workspaces/first/resumes/' + id + '/design/cover');

  view.componentRef.setInput('workspace', 'second');
  view.detectChanges();
  expect(stale.cancelled).toBe(true);
  http.expectOne('/v1/workspaces/second/resumes/' + id + '/design/cover').flush({
    version: 1,
    layout: 'Saved layout',
    document: {
      page: {},
      destinations: [],
      root: {
        handle: 'root',
        role: 'Document',
        style: {},
        children: [
          { handle: 'marker', role: 'Text', text: 'Synthetic draft', style: {}, children: [] },
        ],
      },
    },
  });
  view.detectChanges();
  await view.whenStable();
  view.detectChanges();
  const root: HTMLElement = view.nativeElement;
  expect(root.querySelector('.thumbnail[inert] tf-document-preview')?.textContent).toContain(
    'Synthetic draft',
  );
  expect(root.querySelector('.layout')?.textContent).toContain('Saved layout');
  http.verify();
});
