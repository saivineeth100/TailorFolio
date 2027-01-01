import { TestBed } from '@angular/core/testing';
import { Account } from 'core';
import { of, Subject } from 'rxjs';
import { EngagementDashboard } from './engagement-dashboard';

const revision = '00000000-0000-4000-8000-000000000001';
const workspace = '00000000-0000-4000-8000-000000000002';
const copy = 'aaaaaaaa-0000-4000-8000-000000000003';
const occurrence = '00000000-0000-4000-8000-000000000004';
const counts = {
  requests: 2,
  webRequests: 1,
  pdfRequests: 1,
  first: 0,
  repeat: 0,
  firstObserved: 0,
  automated: 1,
  unknown: 1,
};
const report = {
  asOf: '2026-12-29T10:00:00Z',
  awaitingClassification: 1,
  distributions: [
    {
      distribution: copy,
      measurement: {
        requested: 'WebActivity',
        policyVersion: 1,
        collectionVersion: 2,
        status: 'Disabled',
        disabledAt: '2026-12-29T09:00:00Z',
      },
      coverage: 'Partial',
      retainedFrom: null,
      insufficientEvidence: true,
    },
  ],
  web: {
    pageRequests: 2,
    pixelRequests: 0,
    visibleNavigations: 1,
    firstViews: 0,
    repeatViews: 0,
    firstObservedViews: 0,
  },
  hostedPdf: { viewerSessions: 0, pagesShown: 0, explicitDownloads: 0, offlineOpens: null },
  linkTotals: counts,
  links: [
    {
      distribution: copy,
      occurrence,
      label: 'Portfolio',
      placement: 'profile',
      host: 'example.test',
      counts,
    },
  ],
};

function setup() {
  const read = vi.fn(() => of<unknown>(report));
  TestBed.configureTestingModule({
    imports: [EngagementDashboard],
    providers: [{ provide: Account, useValue: { engagementReport: read } }],
  });
  const fixture = TestBed.createComponent(EngagementDashboard);
  fixture.componentRef.setInput('workspace', workspace);
  fixture.componentRef.setInput('revision', revision);
  fixture.detectChanges();
  const root: HTMLElement = fixture.nativeElement;
  const click = (label: string) => {
    const button = Array.from(root.querySelectorAll('button')).find(
      (element) => element.textContent.trim() === label,
    );
    if (!button) throw new Error('Missing button ' + label);
    button.click();
    fixture.detectChanges();
  };
  const change = (control: HTMLInputElement | HTMLSelectElement, value: string) => {
    control.value = value;
    control.dispatchEvent(new Event(control instanceof HTMLSelectElement ? 'change' : 'input'));
    fixture.detectChanges();
  };
  const submit = () => {
    root.querySelector('form')?.dispatchEvent(new Event('submit', { cancelable: true }));
    fixture.detectChanges();
  };
  return { root, read, submit, fixture, click, change };
}

it('reports partial and disabled coverage and scopes repeated queries to the selected link', () => {
  const { root, read, click, change } = setup();
  expect(read).not.toHaveBeenCalled();
  click('Load report');
  expect(root.textContent).toContain('Partial history');
  expect(root.textContent).toContain('PDF link requests');
  expect(root.textContent).toContain('Web link requests');
  expect(root.textContent).toContain('Measurement disabled');
  expect(root.textContent).not.toContain('Offline opens');
  click('Show breakdown');
  expect(root.textContent).toContain('Offline opens');
  expect(root.querySelector('.bar span')?.getAttribute('style')).toContain('100%');
  click('Filters');
  const [copies, links, classifications] = root.querySelectorAll('select');
  change(copies, copy);
  change(links, occurrence);
  change(classifications, 'Unknown');
  click('Apply filters');
  click('Refresh');
  expect(read).toHaveBeenLastCalledWith(
    workspace,
    revision,
    expect.objectContaining({ distribution: copy, occurrence, linkClassification: 'Unknown' }),
  );
  expect(root.querySelector('.scope')?.textContent).toContain('Portfolio (profile)');
  expect(root.textContent).toContain('Offline opens');
  click('Filters');
  change(copies, '');
  expect(links.value).toBe('');
  click('Reset filters');
  expect(read).toHaveBeenLastCalledWith(workspace, revision, {
    from: expect.any(String),
    until: expect.any(String),
    timeZone: 'UTC',
  });
});

it('includes the last local date, even on a one-day daylight saving transition', () => {
  const { root, click, read, change } = setup();
  click('Filters');
  const [from, through, zone] = root.querySelectorAll('input');
  change(from, '2026-03-08');
  change(through, '2026-03-08');
  change(zone, 'America/New_York');
  click('Apply filters');
  expect(read).toHaveBeenCalledWith(workspace, revision, {
    from: '2026-03-08',
    until: '2026-03-09',
    timeZone: 'America/New_York',
  });
  expect(root.querySelector('[aria-pressed="true"]')).toBeNull();
});

it('uses today in the selected zone for rolling periods across leap day', () => {
  vi.useFakeTimers({ toFake: ['Date'] });
  try {
    vi.setSystemTime(new Date('2024-03-01T01:30:00Z'));
    const { root, click, read, change } = setup();
    click('Filters');
    change(root.querySelectorAll('input')[2], 'America/Los_Angeles');
    click('Apply filters');
    click('30 days');
    expect(read).toHaveBeenLastCalledWith(workspace, revision, {
      from: '2024-01-31',
      until: '2024-03-01',
      timeZone: 'America/Los_Angeles',
    });
    vi.setSystemTime(new Date('2024-03-01T09:30:00Z'));
    click('Refresh');
    expect(read).toHaveBeenLastCalledWith(workspace, revision, {
      from: '2024-02-01',
      until: '2024-03-02',
      timeZone: 'America/Los_Angeles',
    });
  } finally {
    vi.useRealTimers();
  }
});

it('uses Escape to cancel filters without dismissing the review dialog', () => {
  const { root, click, change, fixture } = setup();
  click('Filters');
  const classification = root.querySelectorAll('select')[2];
  change(classification, 'Unknown');
  click('Apply filters');
  click('Filters');
  change(classification, '');
  const escape = new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true });
  classification.dispatchEvent(escape);
  fixture.detectChanges();
  expect(escape.defaultPrevented).toBe(true);
  expect(root.querySelector('form')?.hidden).toBe(true);
  expect(root.querySelector('.scope')?.textContent).toContain('Unknown');
  expect(document.activeElement).toBe(root.querySelector('[aria-controls="report-filters"]'));
});

it('keeps the last report when cancelling invalid filters', () => {
  const { root, click, read, change } = setup();
  click('90 days');
  click('Filters');
  const [from, through, zone] = root.querySelectorAll('input');
  change(from, '2024-01-01');
  expect(root.querySelectorAll('.toolbar button:disabled')).toHaveLength(4);
  change(through, '2025-01-01');
  click('Apply filters');
  expect(root.querySelector('[role="alert"]')?.textContent).toContain('366 days');
  change(through, '2024-12-31');
  change(zone, 'No/SuchZone');
  click('Apply filters');
  expect(root.querySelector('[role="alert"]')?.textContent).toContain('valid time zone');
  click('Filters');
  expect(read).toHaveBeenCalledTimes(1);
  expect(root.textContent).toContain('Copy coverage');
  expect(zone.value).toBe('UTC');
  expect(root.querySelectorAll('.toolbar button:disabled')).toHaveLength(0);
  expect(root.querySelector('form')?.hidden).toBe(true);
});

it('discards a superseded result and rejects a malformed response', () => {
  const { root, read, submit, click } = setup();
  const old = new Subject<unknown>();
  read.mockReturnValueOnce(old).mockReturnValueOnce(of({ ...report, web: { pageRequests: -1 } }));
  submit();
  expect(root.textContent).toContain('Loading engagement report');
  submit();
  old.next(report);
  expect(root.querySelector('[role="alert"]')?.textContent).toContain('report is unavailable');
  expect(root.textContent).not.toContain('Copy coverage');
  click('Retry');
  expect(root.textContent).toContain('Copy coverage');
  expect(root.querySelector('[role="alert"]')).toBeNull();
});
