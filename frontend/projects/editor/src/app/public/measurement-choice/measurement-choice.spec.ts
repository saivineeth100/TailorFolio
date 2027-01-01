import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MeasurementChoice } from './measurement-choice';

const reference = 'a'.repeat(64);
const url = '/v1/public/shares/' + reference + '/measurement';
const viewerUrl = '/v1/public/shares/' + reference + '/pdf/measurement';
const expiresAt = '2099-01-01T00:00:00Z';
const notice = { notice: 'Allow optional measurement of visits.', challenge: 'offer', expiresAt };

function setup(surface: 'web' | 'viewer' = 'web') {
  TestBed.configureTestingModule({
    providers: [provideHttpClient(), provideHttpClientTesting()],
  });
  const fixture = TestBed.createComponent(MeasurementChoice);
  fixture.componentRef.setInput('reference', reference);
  fixture.componentRef.setInput('surface', surface);
  fixture.detectChanges();
  const http = TestBed.inject(HttpTestingController);
  const element: HTMLElement = fixture.nativeElement;

  return {
    fixture,
    http,
    element,
    showNotice: () => {
      http.expectOne({ method: 'GET', url: surface === 'viewer' ? viewerUrl : url }).flush(notice);
      fixture.detectChanges();
    },
    click: (label: string) => {
      const button = Array.from(element.querySelectorAll('button')).find(
        (candidate) => candidate.textContent.trim() === label,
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

it('waits for a full foreground interval after the page request', () => {
  vi.useFakeTimers();
  const foreground = vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('visible');
  const { fixture, http, showNotice, click } = setup();

  try {
    fixture.componentRef.setInput('resumeAvailable', true);
    fixture.detectChanges();
    showNotice();
    click('Allow measurement');
    http.expectOne({ method: 'POST', url }).flush({ proof: 'consent-proof', expiresAt });
    const pageRequest = http.expectOne({ method: 'POST', url: url + '/page-request' });
    vi.advanceTimersByTime(1_000);
    http.expectNone(url + '/page-visible');
    pageRequest.flush(null, {
      status: 204,
      statusText: 'No Content',
      headers: { 'X-TailorFolio-Pixel': 'pixel-ticket' },
    });
    const pixel = http.expectOne({ method: 'GET', url: url + '/pixel' });
    expect(pixel.request.headers.get('X-TailorFolio-Pixel')).toBe('pixel-ticket');
    expect(pixel.request.credentials).toBe('omit');
    expect(pixel.request.responseType).toBe('blob');

    vi.advanceTimersByTime(750);
    foreground.mockReturnValue('hidden');
    document.dispatchEvent(new Event('visibilitychange'));
    vi.advanceTimersByTime(1_000);
    http.expectNone(url + '/page-visible');

    foreground.mockReturnValue('visible');
    document.dispatchEvent(new Event('visibilitychange'));
    vi.advanceTimersByTime(999);
    http.expectNone(url + '/page-visible');
    vi.advanceTimersByTime(1);
    const visible = http.expectOne({ method: 'POST', url: url + '/page-visible' });
    expect(visible.request.body).toEqual({ proof: 'consent-proof' });
    expect(visible.request.credentials).toBe('omit');
    visible.flush(null, { status: 204, statusText: 'No Content' });
    pixel.error(new ProgressEvent('error'));
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('allowed for this visit');
    vi.advanceTimersByTime(1_000);
    http.verify();
  } finally {
    fixture.destroy();
    foreground.mockRestore();
    vi.useRealTimers();
  }
});

it('stops waiting at proof expiry if the raw page request spent time in flight', () => {
  vi.useFakeTimers();
  const foreground = vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('visible');
  const { fixture, http, showNotice, click } = setup();

  try {
    fixture.componentRef.setInput('resumeAvailable', true);
    fixture.detectChanges();
    showNotice();
    click('Allow measurement');
    http.expectOne({ method: 'POST', url }).flush({
      proof: 'consent-proof',
      expiresAt: new Date(Date.now() + 1_250).toISOString(),
    });
    const pageRequest = http.expectOne({ method: 'POST', url: url + '/page-request' });
    vi.advanceTimersByTime(500);
    pageRequest.flush(null, { status: 204, statusText: 'No Content' });
    vi.advanceTimersByTime(750);

    // The pending foreground timer is canceled at the original expiry.
    expect(vi.getTimerCount()).toBe(0);
    vi.advanceTimersByTime(1_000);
    http.expectNone(url + '/page-visible');
    http.verify();
  } finally {
    fixture.destroy();
    foreground.mockRestore();
    vi.useRealTimers();
  }
});

it('keeps a different share session out of the consent request', () => {
  const key = 'tailorfolio.web-measurement-session';
  sessionStorage.setItem(
    key,
    JSON.stringify({ scope: '11936ac2-9cd6-4825-bfda-01a8f031cc6e', handle: 'other', expiresAt }),
  );

  try {
    const { fixture, http, click } = setup();
    http.expectOne({ method: 'GET', url }).flush({
      ...notice,
      sessionScope: 'acef23ae-7f8e-4588-9c40-93b40ff1aaab',
    });
    fixture.detectChanges();
    http.expectNone({ method: 'POST', url });

    click('Allow measurement');
    const choice = http.expectOne({ method: 'POST', url });
    expect(choice.request.body).toEqual({ challenge: 'offer', accepted: true });
    choice.flush(null, { status: 404, statusText: 'Not Found' });
    http.verify();
  } finally {
    sessionStorage.removeItem(key);
  }
});

it('records one viewer start with its own proof after opt-in', () => {
  const { fixture, http, element, showNotice, click } = setup('viewer');
  showNotice();
  http.expectNone({ method: 'POST', url: viewerUrl + '/viewer-request' });
  click('Allow measurement');
  const choice = http.expectOne({ method: 'POST', url: viewerUrl });
  expect(choice.request.body).toEqual({ challenge: 'offer', accepted: true });
  choice.flush({ proof: 'viewer-proof', expiresAt });
  const request = http.expectOne({ method: 'POST', url: viewerUrl + '/viewer-request' });
  expect(request.request.body).toEqual({ proof: 'viewer-proof' });
  expect(request.request.credentials).toBe('omit');
  request.flush(null, { status: 204, statusText: 'No Content' });
  fixture.detectChanges();
  expect(element.querySelector('[role="status"]')?.textContent).toContain(
    'Viewer measurement allowed for this visit.',
  );
  http.verify();
});

it('measures automatic visits without a consent post and stops further activity on opt-out', () => {
  const { http, element, fixture, click } = setup();
  const stopped = vi.fn();
  fixture.componentInstance.stopped.subscribe(stopped);
  const offer = {
    notice: 'Visits are measured.',
    expiresAt,
    automatic: { proof: 'visit', expiresAt, webActivityAllowed: true },
  };
  try {
    http.expectOne({ method: 'GET', url }).flush(offer);
    fixture.detectChanges();
    expect(element.textContent).toContain('Visits are measured.');
    expect(element.textContent).not.toContain('Allow measurement');
    http.expectNone({ method: 'POST', url });
    const pending = http.expectOne(url + '/page-request');
    expect(pending.request.body).toEqual({ proof: 'visit' });
    click('Turn off measurement');
    fixture.detectChanges();
    expect(pending.cancelled).toBe(true);
    expect(stopped).toHaveBeenCalledOnce();
    expect(element.textContent).toContain('measurement is off');
    expect(localStorage.getItem('tailorfolio.measurement-off')).toBe('1');
    click('Turn on measurement');
    http.expectOne({ method: 'GET', url }).flush(offer);
    http.expectOne(url + '/page-request').flush(null);
    http.verify();
  } finally {
    localStorage.removeItem('tailorfolio.measurement-off');
  }
});

it('respects an existing opt-out on hosted PDFs without sending activity', () => {
  localStorage.setItem('tailorfolio.measurement-off', '1');
  try {
    const { http, element, fixture } = setup('viewer');
    http.expectOne(viewerUrl).flush({
      notice: 'Viewer activity',
      expiresAt,
      automatic: { proof: 'viewer', expiresAt, viewerActivityAllowed: true },
    });
    fixture.detectChanges();
    expect(element.textContent).toContain('measurement is off');
    http.verify();
  } finally {
    localStorage.removeItem('tailorfolio.measurement-off');
  }
});

it('uses an automatic PDF grant only for the allowed signals', () => {
  const { http, fixture } = setup('viewer');
  const download = vi.fn();
  const pages = vi.fn();
  fixture.componentInstance.downloadConsent.subscribe(download);
  fixture.componentInstance.viewerConsent.subscribe(pages);
  http.expectOne(viewerUrl).flush({
    notice: 'Download requests',
    expiresAt,
    automatic: { proof: 'file', expiresAt, viewerActivityAllowed: false, downloadAllowed: true },
  });
  expect(download).toHaveBeenCalledWith({ proof: 'file', expiresAt: Date.parse(expiresAt) });
  expect(pages).not.toHaveBeenCalled();
  http.verify();
});

it('keeps PDF links measurable without reporting a viewer start or download', () => {
  const { http, element, fixture } = setup('viewer');
  http.expectOne(viewerUrl).flush({
    notice: 'This PDF measures PDF link requests.',
    expiresAt,
    automatic: {
      proof: 'pdf',
      expiresAt,
      viewerActivityAllowed: false,
      downloadAllowed: false,
      pdfLinksAllowed: true,
    },
  });
  fixture.detectChanges();
  expect(element.textContent).toContain('This PDF measures PDF link requests.');
  expect(element.textContent).toContain('Turn off measurement');
  http.verify();
});
