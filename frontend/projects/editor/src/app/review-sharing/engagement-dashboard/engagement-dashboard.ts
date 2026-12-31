import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Account } from 'core';
import { map, type Subscription } from 'rxjs';
import { engagementReport, placementLabel, type EngagementReport } from '../engagement-report';
import type { Share } from '../review-api';
import { EngagementSummary } from './engagement-summary/engagement-summary';

const dayMilliseconds = 86_400_000;
const classifications = {
  LikelyHuman: 'Likely human',
  SuspectedAutomation: 'Suspected automation',
  Unknown: 'Unknown',
};

type Result =
  | { state: 'idle' | 'loading' }
  | { state: 'error'; message: string }
  | { state: 'ready'; report: EngagementReport };

function shift(day: string, offset: number) {
  return new Date(Date.parse(day) + offset * dayMilliseconds).toISOString().slice(0, 10);
}

function period(days: number, timeZone: string) {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(new Date());
  const part = (type: string) => parts.find((p) => p.type === type)?.value;
  const through = [part('year'), part('month'), part('day')].join('-');
  return { from: shift(through, 1 - days), through };
}

function defaults() {
  return {
    ...period(7, 'UTC'),
    timeZone: 'UTC',
    distribution: '',
    occurrence: '',
    linkClassification: '',
  };
}

@Component({
  selector: 'app-engagement-dashboard',
  imports: [DatePipe, ReactiveFormsModule, EngagementSummary],
  templateUrl: './engagement-dashboard.html',
  styleUrl: './engagement-dashboard.scss',
})
export class EngagementDashboard {
  readonly workspace = input.required<string>();
  readonly revision = input.required<string>();
  readonly copies = input<readonly Share[]>([]);

  private readonly account = inject(Account);
  private readonly destroy = inject(DestroyRef);
  private readonly toggle = viewChild.required<ElementRef<HTMLButtonElement>>('toggle');
  private request?: Subscription;
  private readonly knownCopies = signal<readonly string[]>([]);
  private readonly knownLinks = signal<EngagementReport['links']>([]);

  protected readonly applied = signal(defaults());
  protected readonly filters = inject(FormBuilder).nonNullable.group(this.applied());
  protected readonly placementLabel = placementLabel;
  protected readonly expanded = signal(false);
  protected readonly editing = signal(false);
  protected readonly issue = signal('');
  protected readonly result = signal<Result>({ state: 'idle' });
  protected readonly classifications = Object.entries(classifications);
  protected readonly periods = [7, 30, 90];
  protected readonly activeDays = signal(7);
  protected readonly copyIds = computed(() => [
    ...new Set([...this.copies().map((copy) => copy.id), ...this.knownCopies()]),
  ]);
  protected readonly distribution = toSignal(this.filters.controls.distribution.valueChanges, {
    initialValue: '',
  });
  protected readonly links = computed(() =>
    this.knownLinks().filter((link) => link.distribution === this.distribution()),
  );
  protected readonly scope = computed(() => {
    const { distribution, occurrence, linkClassification } = this.applied();
    const link = this.knownLinks().find(
      (row) => row.distribution === distribution && row.occurrence === occurrence,
    );
    return [
      distribution ? 'Copy ' + distribution.slice(0, 8) : '',
      link ? link.label + ' (' + placementLabel(link.placement) + ')' : '',
      this.classifications.find(([key]) => key === linkClassification)?.[1],
    ]
      .filter(Boolean)
      .join(' / ');
  });

  constructor() {
    effect(() => {
      const control = this.filters.controls.occurrence;
      if (this.links().length) control.enable();
      else control.disable();
    });
  }

  protected toggleFilters() {
    this.issue.set('');
    this.filters.reset(this.applied());
    this.editing.update((open) => !open);
  }

  protected apply() {
    const values = this.filters.getRawValue();
    values.timeZone = values.timeZone.trim();
    const days = (Date.parse(values.through) - Date.parse(values.from)) / dayMilliseconds + 1;
    if (
      values.from.length !== 10 ||
      values.through.length !== 10 ||
      values.through >= '9999-12-31' ||
      !Number.isFinite(days) ||
      days < 1 ||
      days > 366 ||
      !values.timeZone
    ) {
      this.issue.set('Enter a time zone and a date range of 1 to 366 days.');
      return;
    }
    try {
      const dates = period(days, values.timeZone);
      this.activeDays.set(
        dates.through === values.through && this.periods.includes(days) ? days : 0,
      );
    } catch {
      this.issue.set('Enter a valid time zone, such as UTC or America/New_York.');
      return;
    }
    this.applied.set(values);
    this.toggle().nativeElement.focus();
    this.refresh();
  }

  protected clearScope() {
    this.applied.update((values) => ({
      ...values,
      distribution: '',
      occurrence: '',
      linkClassification: '',
    }));
    this.toggle().nativeElement.focus();
    this.refresh();
  }

  protected reset() {
    this.applied.set(defaults());
    this.activeDays.set(7);
    this.toggle().nativeElement.focus();
    this.refresh();
  }

  protected chooseDays(days: number) {
    this.activeDays.set(days);
    this.refresh();
  }

  /** Load only on an explicit report action. Editing a revision never requests activity. */
  refresh() {
    this.request?.unsubscribe();
    this.editing.set(false);
    this.issue.set('');
    const days = this.activeDays();
    if (days) this.applied.update((values) => ({ ...values, ...period(days, values.timeZone) }));
    const { from, through, timeZone, distribution, occurrence, linkClassification } =
      this.applied();
    this.result.set({ state: 'loading' });
    this.request = this.account
      .engagementReport(this.workspace(), this.revision(), {
        from,
        // The picker includes the last day. The API uses an exclusive local calendar boundary.
        until: shift(through, 1),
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
          this.result.set({ state: 'ready', report });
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
}
