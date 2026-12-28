import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MeasurementChoice } from './measurement-choice';

const reference = 'a'.repeat(64);
const url = '/v1/public/shares/' + reference + '/measurement';
const expiresAt = '2099-01-01T00:00:00Z';
const notice = { notice: 'Allow optional measurement of visits.', challenge: 'offer', expiresAt };

function setup() {
  TestBed.configureTestingModule({
    providers: [provideHttpClient(), provideHttpClientTesting()],
  });
  const fixture = TestBed.createComponent(MeasurementChoice);
  fixture.componentRef.setInput('reference', reference);
  fixture.detectChanges();
  const http = TestBed.inject(HttpTestingController);
  const element: HTMLElement = fixture.nativeElement;

  return {
    fixture,
    http,
    element,
    showNotice: () => {
      http.expectOne({ method: 'GET', url }).flush(notice);
      fixture.detectChanges();
    },
    click: (label: string) => {
      const button = Array.from(element.querySelectorAll('button')).find(
        (candidate) => candidate.textContent === label,
      );
      if (!button) throw new Error('Missing activity measurement action');
      button.click();
    },
  };
}

it('keeps malformed or unavailable offers out of the page', () => {
  const { fixture, http, element } = setup();
  http.expectOne({ method: 'GET', url }).flush({ ...notice, expiresAt: 'invalid' });
  fixture.detectChanges();
  expect(element.querySelector('aside')).toBeNull();
  http.verify();
});

it('keeps a declined choice local', () => {
  const { fixture, http, element, showNotice, click } = setup();
  showNotice();
  click('Continue without measurement');
  fixture.detectChanges();
  expect(element.querySelector('[role="status"]')?.textContent).toContain('off for this visit');
  http.verify();
});

it('submits one post-consent page request using the proof returned by the server', () => {
  const { fixture, http, element, showNotice, click } = setup();
  showNotice();
  click('Allow measurement');
  click('Allow measurement');
  const choice = http.expectOne({ method: 'POST', url });
  expect(choice.request.body).toEqual({ challenge: 'offer', accepted: true });
  expect(choice.request.credentials).toBe('omit');
  http.expectNone(url + '/page-request');

  choice.flush({ proof: 'consent-proof', expiresAt });
  const signal = http.expectOne({ method: 'POST', url: url + '/page-request' });
  expect(signal.request.body).toEqual({ proof: 'consent-proof' });
  expect(signal.request.credentials).toBe('omit');
  expect(signal.request.referrerPolicy).toBe('no-referrer');
  signal.flush(null, { status: 204, statusText: 'No Content' });
  fixture.detectChanges();
  expect(element.querySelector('[role="status"]')?.textContent).toContain('allowed for this visit');
  http.verify();
});

it('does not submit activity when the consent response has no usable proof', () => {
  const { fixture, http, element, showNotice, click } = setup();
  showNotice();
  click('Allow measurement');
  http.expectOne({ method: 'POST', url }).flush({ expiresAt });
  fixture.detectChanges();
  expect(element.querySelector('[role="status"]')?.textContent).toContain('unavailable');
  http.verify();
});

it('reports unavailable activity measurement when intake fails', () => {
  const { fixture, http, element, showNotice, click } = setup();
  showNotice();
  click('Allow measurement');
  http.expectOne({ method: 'POST', url }).flush({ proof: 'consent-proof', expiresAt });
  http.expectOne({ method: 'POST', url: url + '/page-request' }).flush(null, {
    status: 503,
    statusText: 'Service Unavailable',
  });
  fixture.detectChanges();
  expect(element.querySelector('[role="status"]')?.textContent).toContain('unavailable');
  http.verify();
});

it('cancels an in-flight choice when the share view is removed', () => {
  const { fixture, http, showNotice, click } = setup();
  showNotice();
  click('Allow measurement');
  const choice = http.expectOne({ method: 'POST', url });
  fixture.destroy();
  expect(choice.cancelled).toBe(true);
  http.verify();
});
