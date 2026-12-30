import { TestBed } from '@angular/core/testing';
import { Account } from 'core';
import { of, Subject } from 'rxjs';
import { EngagementDashboard } from './engagement-dashboard';

const revision = '00000000-0000-4000-8000-000000000001';
const workspace = '00000000-0000-4000-8000-000000000002';
const copy = 'aaaaaaaa-0000-4000-8000-000000000003';
const occurrence = '00000000-0000-4000-8000-000000000004';
const counts = { requests: 2, first: 0, repeat: 0, firstObserved: 0, automated: 1, unknown: 1 };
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
  const submit = () => {
    root.querySelector('form')?.dispatchEvent(new Event('submit', { cancelable: true }));
    fixture.detectChanges();
  };
  return { root, read, submit, fixture };
}

it('reports partial and disabled coverage and scopes repeated queries to the selected link', () => {
  const { root, read, submit, fixture } = setup();
  submit();
  expect(root.textContent).toContain('Partial history');
  expect(root.textContent).toContain('Measurement disabled');
  expect(root.textContent).toContain('Offline opens');
  const [copies, links, classifications] = root.querySelectorAll('select');
  copies.value = copy;
  copies.dispatchEvent(new Event('change'));
  fixture.detectChanges();
  links.value = occurrence;
  links.dispatchEvent(new Event('change'));
  classifications.value = 'Unknown';
  submit();
  expect(read).toHaveBeenLastCalledWith(
    workspace,
    revision,
    expect.objectContaining({ distribution: copy, occurrence, linkClassification: 'Unknown' }),
  );
});

it('discards a superseded result and rejects a malformed response', () => {
  const { root, read, submit } = setup();
  const old = new Subject<unknown>();
  read.mockReturnValueOnce(old).mockReturnValueOnce(of({ ...report, web: { pageRequests: -1 } }));
  submit();
  expect(root.textContent).toContain('Loading engagement report');
  submit();
  old.next(report);
  expect(root.querySelector('[role="alert"]')?.textContent).toContain('report is unavailable');
  expect(root.textContent).not.toContain('Copy coverage');
});
