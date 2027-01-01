import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, input, model } from '@angular/core';
import { measurementGuidance } from '../../review-api';
import {
  coverageLabels,
  linkMetrics,
  pdfMetrics,
  placementLabel,
  webMetrics,
  type EngagementReport,
} from '../../engagement-report';

@Component({
  imports: [DatePipe, DecimalPipe],
  selector: 'app-engagement-summary',
  styleUrl: './engagement-summary.scss',
  templateUrl: './engagement-summary.html',
})
export class EngagementSummary {
  readonly report = input.required<EngagementReport>();
  readonly expanded = model(false);
  protected readonly placementLabel = placementLabel;
  protected readonly measurementGuidance = measurementGuidance;
  protected readonly coverageLabels = coverageLabels;
  protected readonly linkMetrics = linkMetrics;
  protected readonly measured = computed(() =>
    this.report().distributions.some(
      (copy) => copy.coverage !== 'TrackingOff' && copy.coverage !== 'Unavailable',
    ),
  );

  protected readonly cards = computed(() => {
    const { web, hostedPdf, linkTotals } = this.report();
    return [
      {
        title: 'Hosted web',
        icon: 'M3 4h18v13H3zM8 21h8m-4-4v4',
        primary: 'Visible navigations',
        count: web.visibleNavigations,
        rows: webMetrics
          .filter(([key]) => key !== 'visibleNavigations')
          .map(([key, label]) => ({ label, value: web[key] })),
      },
      {
        title: 'Hosted PDF',
        icon: 'M5 3h9l5 5v13H5zM14 3v6h5M9 13h6m-6 4h4',
        primary: 'Viewer starts',
        count: hostedPdf.viewerSessions,
        rows: [
          ...pdfMetrics
            .filter(([key]) => key !== 'viewerSessions')
            .map(([key, label]) => ({ label, value: hostedPdf[key] })),
          { label: 'Offline opens', value: null },
        ],
      },
      {
        title: 'Direct web links',
        icon: 'M10 13a5 5 0 0 0 7 0l3-3a5 5 0 0 0-7-7l-2 2M14 11a5 5 0 0 0-7 0l-3 3a5 5 0 0 0 7 7l2-2',
        primary: 'Requests',
        count: linkTotals.requests,
        rows: linkMetrics
          .filter(([key]) => key !== 'requests')
          .map(([key, label]) => ({ label, value: linkTotals[key] })),
      },
    ];
  });
}
