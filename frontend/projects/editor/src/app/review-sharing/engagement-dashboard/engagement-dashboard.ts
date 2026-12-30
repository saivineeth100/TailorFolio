import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  afterNextRender,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  Injector,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Account } from 'core';
import { map, type Subscription } from 'rxjs';
import {
  coverageLabels,
  engagementReport,
  linkMetrics,
  pdfMetrics,
  webMetrics,
  type EngagementReport,
} from '../engagement-report';
import type { Share } from '../review-api';

const dayMilliseconds = 86_400_000;
const classifications = {
  LikelyHuman: 'Likely human',
  SuspectedAutomation: 'Suspected automation',
  Unknown: 'Unknown',
};

type Result =
  | { state: 'idle' | 'loading' }
  | { state: 'error'; message: string }
  | { state: 'ready'; report: EngagementReport; range: string };

@Component({
  selector: 'app-engagement-dashboard',
  imports: [DatePipe],
  templateUrl: './engagement-dashboard.html',
  styleUrl: './engagement-dashboard.scss',
})
export class EngagementDashboard {
  readonly workspace = input.required<string>();
  readonly revision = input.required<string>();
  readonly copies = input<readonly Share[]>([]);

  private readonly injector = inject(Injector);
  private readonly filters = viewChild.required<ElementRef<HTMLFormElement>>('filters');
  private readonly summary = viewChild<ElementRef<HTMLElement>>('summary');
  private readonly account = inject(Account);
  private readonly destroy = inject(DestroyRef);
  private readonly now = Date.now();
  private request?: Subscription;
  private readonly knownCopies = signal<readonly string[]>([]);
  private readonly knownLinks = signal<EngagementReport['links']>([]);

  protected readonly fromDate = new Date(this.now - 6 * dayMilliseconds).toISOString().slice(0, 10);
  protected readonly untilDate = new Date(this.now + dayMilliseconds).toISOString().slice(0, 10);
  protected readonly distribution = signal('');
  protected readonly occurrence = signal('');
  protected readonly result = signal<Result>({ state: 'idle' });
  protected readonly coverageLabels = coverageLabels;
  protected readonly webMetrics = webMetrics;
  protected readonly pdfMetrics = pdfMetrics;
  protected readonly linkMetrics = linkMetrics;
  protected readonly classifications = Object.entries(classifications);
  protected readonly copyIds = computed(() => [
    ...new Set([...this.copies().map((copy) => copy.id), ...this.knownCopies()]),
  ]);
  protected readonly links = computed(() =>
    this.knownLinks().filter((link) => link.distribution === this.distribution()),
  );

  protected copyName(id: string) {
    return 'Copy ' + id.slice(0, 8);
  }

  protected selectCopy(id: string) {
    this.distribution.set(id);
    this.occurrence.set('');
  }

  protected load(from: string, until: string, timeZone: string, linkClassification: string) {
    this.request?.unsubscribe();
    const days = (Date.parse(until) - Date.parse(from)) / dayMilliseconds;
    timeZone = timeZone.trim();
    if (!Number.isFinite(days) || days < 1 || days > 366 || !timeZone) {
      this.result.set({
        state: 'error',
        message: 'Enter a time zone and a date range of 1 to 366 days.',
      });
      return;
    }

    const distribution = this.distribution();
    const occurrence = this.occurrence();
    const linkLabel = this.links().find((link) => link.occurrence === occurrence)?.label;
    const classLabel = this.classifications.find(([key]) => key === linkClassification)?.[1];
    const range = [
      from + ' to ' + until + ' (end excluded), ' + timeZone,
      distribution ? this.copyName(distribution) : 'all copies',
      linkLabel,
      classLabel ? 'link classification: ' + classLabel : undefined,
    ]
      .filter(Boolean)
      .join(' / ');
    this.result.set({ state: 'loading' });
    this.request = this.account
      .engagementReport(this.workspace(), this.revision(), {
        from,
        until,
        timeZone,
        ...(distribution ? { distribution } : {}),
        ...(occurrence ? { occurrence } : {}),
        ...(linkClassification ? { linkClassification } : {}),
      })
      .pipe(map(engagementReport), takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (report) => {
          this.knownCopies.update((copies) => [
            ...new Set([...copies, ...report.distributions.map((copy) => copy.distribution)]),
          ]);
          if (!occurrence) {
            this.knownLinks.update((links) => [
              ...links.filter((link) => !!distribution && link.distribution !== distribution),
              ...report.links,
            ]);
          }
          this.result.set({ state: 'ready', report, range });
          // Keep the new counts in view unless the user already left the filters.
          afterNextRender(
            () => {
              const form = this.filters().nativeElement;
              if (form.contains(form.ownerDocument.activeElement)) {
                this.summary()?.nativeElement.scrollIntoView({ block: 'start' });
              }
            },
            { injector: this.injector },
          );
        },
        error: (error: unknown) => {
          const invalid = error instanceof HttpErrorResponse && error.status === 422;
          this.result.set({
            state: 'error',
            message: invalid
              ? 'Check the time zone or narrow the report to one copy and an earlier end date.'
              : 'The report is unavailable. Check your access or try again.',
          });
        },
      });
  }

  protected hasCoverage(report: EngagementReport) {
    return report.distributions.some(
      (copy) => copy.coverage !== 'TrackingOff' && copy.coverage !== 'Unavailable',
    );
  }
}
