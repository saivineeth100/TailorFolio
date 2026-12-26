import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Account } from 'core';
import { DraftDesignEditor } from './draft-design';

it('opens the private saved design, previews current content and retries with the original request key', () => {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const http = TestBed.inject(HttpTestingController);
  TestBed.inject(Account).check('editor').subscribe();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'owner', roles: ['User'] });
  const fixture = TestBed.createComponent(DraftDesignEditor);
  const id = '4a13362b-c321-4346-a47d-ad2466ee86e9';
  fixture.componentRef.setInput('workspace', 'w');
  fixture.componentRef.setInput('id', id);
  fixture.componentRef.setInput('title', 'Draft');
  const root: HTMLElement = fixture.nativeElement;
  const change = () => fixture.detectChanges();
  const prefix = '/v1/workspaces/w';
  const studio = prefix + '/design-studio';
  const path = studio + '/drafts/' + id;
  const design = {
    schema: 1,
    root: 'page',
    nodes: [{ id: 'page', component: 'page-layout', componentVersion: 1, children: [] }],
    unplaced: [],
  };
  change();
  http
    .expectOne(path)
    .flush({ reference: { draft: id, draftVersion: 1, version: 0 }, design, items: [] });
  http
    .expectOne(studio + '/library')
    .flush({ templates: [], themes: [], components: [], records: [], fonts: [] });
  change();
  function csrf() {
    http.expectOne('/v1/auth/csrf').flush({ token: 'fixture' });
  }
  csrf();
  http.expectOne(path + '/preview').flush({
    owner: {
      root: { handle: 'one', role: 'Text', text: 'Project text', children: [], style: {} },
      destinations: [],
      page: {},
    },
    ownerReferences: [],
    diagnostics: [],
  });
  change();
  expect(root.querySelector('tf-document-preview')?.textContent).toContain('Project text');
  function click(label: string) {
    const button = [...root.querySelectorAll('button')].find(
      (b) => b.textContent?.trim() === label,
    );
    if (!button || button.disabled) throw new Error('Button unavailable ' + label);
    button.click();
    change();
  }
  click('Save design to resume');
  csrf();
  const endpoint = prefix + '/resumes/' + id + '/design';
  const lost = http.expectOne(endpoint);
  expect(lost.request.body).toMatchObject({ expectedVersion: 1, design });
  lost.flush(null, { status: 503, statusText: 'Offline' });
  change();
  click('Retry save');
  csrf();
  const retry = http.expectOne(endpoint);
  expect(retry.request.body).toEqual(lost.request.body);
  retry.flush({ draft: id, draftVersion: 2, version: 1 });
  change();
  expect(root.querySelector('[role=status]')?.textContent).toContain('Design saved');
  csrf();
  const updated = http.expectOne(path + '/preview');
  expect(updated.request.body.expectedVersion).toBe(2);
  updated.flush(null, { status: 503, statusText: 'Offline' });
  change();
  expect(root.querySelector('.preview [role=status]')?.textContent).toContain(
    'could not be loaded',
  );

  click('Refresh preview');
  csrf();
  http.expectOne(path + '/preview').flush(null, { status: 412, statusText: 'Version mismatch' });
  change();
  expect(root.querySelector('.preview [role=status]')?.textContent).toContain(
    'Reload the saved design',
  );
  expect(
    [...root.querySelectorAll('button')].some(
      (button) => button.textContent?.trim() === 'Reload saved design' && !button.disabled,
    ),
  ).toBe(true);
  http.verify();
});
