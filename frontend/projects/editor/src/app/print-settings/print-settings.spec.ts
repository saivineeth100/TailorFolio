import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Account } from 'core';
import { PrintSettings } from './print-settings';

it('preserves the edited value and request key after an offline save', () => {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const http = TestBed.inject(HttpTestingController);
  TestBed.inject(Account).check('editor').subscribe();
  http.expectOne('/v1/access/editor').flush(null, { status: 204, statusText: 'OK' });
  http.expectOne('/v1/auth/session').flush({ userId: 'u', roles: ['User'] });
  const fixture = TestBed.createComponent(PrintSettings);
  const root: HTMLElement = fixture.nativeElement;
  const url = '/v1/workspaces/w/print-defaults';
  http.expectOne('/v1/workspaces/current').flush({ id: 'w' });
  http.expectOne(url).flush({ paper: 'a4', orientation: 'portrait', version: 3 });
  fixture.detectChanges();
  const paper = root.querySelector('select')!;
  paper.value = 'letter';
  paper.dispatchEvent(new Event('change'));
  fixture.detectChanges();
  function save() {
    root.querySelector('button')!.click();
    http.expectOne('/v1/auth/csrf').flush({ token: 'fixture' });
    return http.expectOne({ method: 'POST', url });
  }
  const failed = save();
  expect(failed.request.body.expectedVersion).toBe(3);
  failed.error(new ProgressEvent('error'));
  fixture.detectChanges();
  expect(paper.value).toBe('letter');
  expect(root.textContent).toContain('Retry');
  const retry = save();
  expect(retry.request.body).toEqual(failed.request.body);
  retry.flush({ id: 'operation', workspace: 'w', version: 4 });
  fixture.detectChanges();
  expect(root.textContent).toContain('Saved');
  paper.value = 'a4';
  paper.dispatchEvent(new Event('change'));
  fixture.detectChanges();
  const changed = save();
  expect(changed.request.body.key).not.toBe(failed.request.body.key);
  changed.flush(null, { status: 412, statusText: 'Conflict' });
  fixture.detectChanges();
  expect(root.textContent).toContain('Discard and reload');
  expect(paper.value).toBe('a4');
  http.verify();
});
