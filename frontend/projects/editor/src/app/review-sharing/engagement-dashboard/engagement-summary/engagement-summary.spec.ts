import { TestBed } from '@angular/core/testing';
import { EngagementSummary } from './engagement-summary';

describe('EngagementSummary', () => {
  for (const coverage of ['TrackingOff', 'Unavailable'] as const) {
    it('distinguishes ' + coverage + ' from measured copies with zero counts', () => {
      const fixture = TestBed.createComponent(EngagementSummary);
      const root: HTMLElement = fixture.nativeElement;
      const report = {
        asOf: '2026-12-29T10:00:00Z',
        awaitingClassification: 0,
        distributions: [
          {
            distribution: 'aaaaaaaa-0000-4000-8000-000000000003',
            coverage,
            measurement: {
              status: coverage === 'Unavailable' ? 'PolicyUnavailable' : 'Disabled',
              policyVersion: null,
            },
          },
        ],
      };
      fixture.componentRef.setInput('report', report);
      fixture.detectChanges();
      expect(root.textContent).toContain('Copy aaaaaaaa');
      expect(root.textContent).toContain('no reportable activity');
      if (coverage === 'Unavailable') {
        expect(root.textContent).toContain('created before measurement was enabled');
        fixture.componentRef.setInput('report', {
          ...report,
          distributions: [
            {
              ...report.distributions[0],
              measurement: { status: 'PolicyUnavailable', policyVersion: 2 },
            },
          ],
        });
        fixture.detectChanges();
        expect(root.textContent).toContain('policy for this link is no longer active');
        expect(root.textContent).not.toContain('created before measurement was enabled');
      } else {
        expect(root.textContent).not.toContain('Use a new link');
      }
      expect(root.querySelector('.metrics')).toBeNull();
      expect(root.querySelector('button')).toBeNull();
      fixture.componentRef.setInput('report', { ...report, distributions: [] });
      fixture.detectChanges();
      expect(root.textContent).toContain('No delivery copies');
      expect(root.textContent).not.toContain('Copy aaaaaaaa');
    });
  }
});
