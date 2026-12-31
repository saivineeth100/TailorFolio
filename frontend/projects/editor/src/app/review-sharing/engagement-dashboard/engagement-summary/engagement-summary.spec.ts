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
            measurement: { status: 'Disabled' },
          },
        ],
      };
      fixture.componentRef.setInput('report', report);
      fixture.detectChanges();
      expect(root.textContent).toContain('Copy aaaaaaaa');
      expect(root.textContent).toContain('no reportable activity');
      expect(root.querySelector('.metrics')).toBeNull();
      expect(root.querySelector('button')).toBeNull();
      fixture.componentRef.setInput('report', { ...report, distributions: [] });
      fixture.detectChanges();
      expect(root.textContent).toContain('No delivery copies');
      expect(root.textContent).not.toContain('Copy aaaaaaaa');
    });
  }
});
