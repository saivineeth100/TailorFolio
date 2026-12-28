import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  computed,
  DestroyRef,
  inject,
  input,
  type OnInit,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Account } from 'core';
import { finalize, map, type Observable } from 'rxjs';
import type { DraftField } from '../fork-editor/draft-api';
import { fieldId, fieldLabel } from '../fork-editor/draft-content';
import { readJob, type Job, type Revision } from '../source-picker/context';
import {
  decide,
  generate,
  interpret,
  search,
  settings,
  type Assessment,
  type Criterion,
  type Decision,
  type Suggestion,
} from './tailoring-api';

function ineligible(field: DraftField) {
  if (field.locked) return 'Locked';
  if (field.hidden) return 'Hidden';
  if (field.unavailable) return 'Source unavailable';
  if (field.review) return 'Source needs review';
  return field.allowsWording ? '' : 'Protected wording';
}

@Component({
  selector: 'app-tailoring-review',
  templateUrl: './tailoring-review.html',
  styleUrl: './tailoring-review.scss',
})
export class TailoringReview implements OnInit {
  readonly workspace = input.required<string>();
  readonly draft = input.required<string>();
  readonly application = input.required<string>();
  readonly version = input.required<number>();
  readonly fields = input.required<readonly DraftField[]>();
  readonly itemNames = input.required<Readonly<Record<string, string>>>();
  readonly recordNames = input.required<Readonly<Record<string, string>>>();
  readonly blocked = input(false);
  readonly busyChange = output<boolean>();
  readonly reloadDraft = output<void>();

  private readonly account = inject(Account);
  private readonly destroy = inject(DestroyRef);
  private readonly requestKeys = new Map<string, string>();
  private nextCriterion = 1;
  private readonly confirmedVersion = signal(0);

  protected readonly job = signal<Revision<Job> | null>(null);
  protected readonly criteria = signal<Criterion[]>([]);
  protected readonly evidence = signal<{ version: number; assessments: Assessment[] } | null>(null);
  protected readonly includeRelated = signal(true);
  protected readonly settings = settings;
  protected readonly suggestions = signal<Suggestion[]>([]);
  protected readonly skipped = signal<Record<string, number>>({});
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly focus = signal('concision');
  protected readonly selected = signal('');
  protected readonly locked = computed(
    () => this.blocked() || this.busy() || this.version() < this.confirmedVersion(),
  );
  protected readonly draftBehind = computed(() => this.version() < this.confirmedVersion());
  protected readonly targets = computed(() =>
    this.fields()
      .filter((field) => field.source)
      .map((field) => {
        const id = fieldId(field);
        return {
          id,
          field,
          label: (this.itemNames()[field.item] ?? 'Resume field') + ' / ' + fieldLabel(field),
          skip: this.skipped()[id] === this.version() ? 'No longer eligible' : ineligible(field),
        };
      }),
  );

  protected readonly criteriaReady = computed(
    () =>
      this.criteria().length > 0 && this.criteria().every((criterion) => !criterion.needsReview),
  );
  protected readonly canGenerate = computed(
    () =>
      !!this.focus().trim() &&
      this.targets().some((row) => row.id === this.selected() && !row.skip),
  );

  ngOnInit() {
    this.loadJob();
  }

  protected loadJob() {
    this.run(
      this.account.context(this.workspace(), 'jobs', this.application()).pipe(map(readJob)),
      (job) => {
        if (job.value.id !== this.application()) {
          this.message.set('The linked job is unavailable.');
          return;
        }
        if (job.version !== this.job()?.version) {
          this.criteria.set([]);
          this.evidence.set(null);
        }
        this.job.set(job);
      },
      () => this.message.set('Could not load the linked job. Try again.'),
    );
  }

  protected interpretJob() {
    const job = this.job();
    if (!job || this.locked()) return;
    this.run(
      interpret(this.account, this.workspace(), job.value.id, job.version),
      (criteria) => {
        this.nextCriterion = Math.max(0, ...criteria.map(({ id }) => id)) + 1;
        this.criteria.set(criteria);
        this.evidence.set(null);
        if (!criteria.length) this.message.set('No requirements were found. Add one below.');
      },
      () =>
        this.message.set(
          'Could not interpret this description. Reload the job or add requirements manually.',
        ),
    );
  }

  protected add(topic: string) {
    const value = topic.trim();
    if (!value || this.criteria().length >= 100) return false;
    this.criteria.update((criteria) => [
      ...criteria,
      {
        id: this.nextCriterion++,
        topic: value,
        priority: 'Required',
        setting: 'Any',
        needsReview: false,
        evidence: 'Unassessed',
      },
    ]);
    this.evidence.set(null);
    return true;
  }

  protected edit(
    id: number,
    change: Partial<Pick<Criterion, 'priority' | 'setting' | 'needsReview'>>,
  ) {
    this.criteria.update((criteria) =>
      criteria.map((criterion) => (criterion.id === id ? { ...criterion, ...change } : criterion)),
    );
    this.evidence.set(null);
  }

  protected setting(id: number, value: string) {
    const choice = settings.find(([key]) => key === value);
    if (choice) this.edit(id, { setting: choice[0] });
  }

  protected remove(id: number) {
    this.criteria.update((criteria) => criteria.filter((criterion) => criterion.id !== id));
    this.evidence.set(null);
  }

  protected related(checked: boolean) {
    this.includeRelated.set(checked);
    this.evidence.set(null);
  }

  protected searchEvidence() {
    const job = this.job();
    const criteria = this.criteria();
    if (
      !job ||
      this.locked() ||
      !criteria.length ||
      criteria.some((criterion) => criterion.needsReview)
    )
      return;
    const version = this.version();
    this.evidence.set(null);
    this.run(
      search(
        this.account,
        this.workspace(),
        this.draft(),
        job.value.id,
        job.version,
        criteria,
        this.includeRelated(),
      ),
      (assessments) => this.evidence.set({ version, assessments }),
      () =>
        this.message.set('Evidence has changed or is unavailable. Reload the job and try again.'),
    );
  }

  protected requestSuggestion() {
    const target = this.targets().find((row) => row.id === this.selected());
    const focus = this.focus().trim();
    if (!target || target.skip || !focus || this.locked()) return;
    const version = this.version();
    const key = JSON.stringify(['generate', version, target.id, focus]);
    this.run(
      generate(
        this.account,
        this.workspace(),
        this.draft(),
        target.field,
        focus,
        this.requestId(key),
      ),
      (suggestion) => {
        this.requestKeys.delete(key);
        this.suggestions.update((rows) => [
          ...rows.filter((row) => row.id !== suggestion.id),
          suggestion,
        ]);
        this.message.set('Suggestion ready for review.');
        if (suggestion.draftVersion > version) {
          this.confirmedVersion.set(suggestion.draftVersion);
          this.reloadDraft.emit();
        }
      },
      (error) => {
        this.clearFailedKey(key, error);
        const status = this.status(error);
        if (status === 404 || status === 409) {
          this.skipped.update((fields) => ({ ...fields, [target.id]: version }));
          this.message.set('This field is no longer eligible for suggestions.');
        } else if (status === 422) {
          this.message.set(
            'The source could not support this edit. Try a narrower focus or edit the wording manually.',
          );
        } else {
          this.message.set('Could not confirm the suggestion. Try again.');
        }
      },
    );
  }

  protected stale(suggestion: Suggestion) {
    return (
      suggestion.needsRefresh || this.draftBehind() || suggestion.draftVersion !== this.version()
    );
  }

  protected decision(suggestion: Suggestion, action: Decision) {
    if (this.locked() || (action === 'accept' && this.stale(suggestion))) return;
    const version = this.version();
    const key = JSON.stringify([action, suggestion.id, version]);
    const request = { action, expectedDraftVersion: version, requestId: this.requestId(key) };
    this.run(
      decide(this.account, this.workspace(), this.draft(), suggestion, request),
      (next) => {
        this.requestKeys.delete(key);
        const state =
          action === 'accept'
            ? 'Accepted'
            : action === 'reject'
              ? 'Rejected'
              : suggestion.state === 'Rejected'
                ? 'Pending'
                : 'Undone';
        this.suggestions.update((rows) =>
          rows.map((row) =>
            row.id === suggestion.id
              ? {
                  ...row,
                  state,
                  draftVersion: next,
                  needsRefresh: state === 'Pending',
                  sourceText: null,
                  previousText: null,
                  text: null,
                  reason: null,
                }
              : row,
          ),
        );
        this.message.set(
          action === 'accept'
            ? 'Wording accepted and saved.'
            : action === 'reject'
              ? 'Suggestion rejected.'
              : 'Decision undone.',
        );
        if (next !== version) {
          this.confirmedVersion.set(next);
          this.reloadDraft.emit();
        }
      },
      (error) => {
        this.clearFailedKey(key, error);
        const status = this.status(error);
        if (status === 404 || status === 409 || status === 412) {
          if (status === 412) this.confirmedVersion.set(version + 1);
          this.suggestions.update((rows) =>
            rows.map((row) =>
              row.id === suggestion.id
                ? {
                    ...row,
                    needsRefresh: true,
                    sourceText: null,
                    previousText: null,
                    text: null,
                    reason: null,
                  }
                : row,
            ),
          );
          this.reloadDraft.emit();
          this.message.set(
            'This suggestion has changed or is no longer eligible. Generate a new suggestion to review current wording.',
          );
        } else {
          this.message.set('Could not confirm the decision. Try again.');
        }
      },
    );
  }

  protected label(suggestion: Suggestion) {
    return (
      this.targets().find(
        ({ field }) => field.item === suggestion.item && field.key === suggestion.key,
      )?.label ?? 'Resume field'
    );
  }

  protected evidenceName(match: { record: string }) {
    return this.recordNames()[match.record] ?? 'Profile evidence';
  }

  protected statusLabel(value: string) {
    switch (value) {
      case 'NeedsConfirmation':
        return 'Needs confirmation';
      case 'NonExpiring':
        return 'Non-expiring';
      case 'Missing':
        return 'Evidence gap';
      default:
        return value;
    }
  }

  private requestId(key: string) {
    const id = this.requestKeys.get(key) ?? crypto.randomUUID();
    this.requestKeys.set(key, id);
    return id;
  }

  private status(error: unknown) {
    return error instanceof HttpErrorResponse ? error.status : 0;
  }

  private clearFailedKey(key: string, error: unknown) {
    const status = this.status(error);
    if (status >= 400 && status < 500) this.requestKeys.delete(key);
  }

  private run<T>(
    request: Observable<T>,
    next: (value: T) => void,
    error: (failure: unknown) => void,
  ) {
    if (this.busy()) return;
    this.busy.set(true);
    this.busyChange.emit(true);
    this.message.set('');
    request
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => {
          this.busy.set(false);
          this.busyChange.emit(false);
        }),
      )
      .subscribe({ next, error });
  }
}
