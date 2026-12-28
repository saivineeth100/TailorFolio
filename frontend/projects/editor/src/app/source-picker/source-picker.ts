import {
  Component,
  DestroyRef,
  Injector,
  afterNextRender,
  ElementRef,
  viewChild,
  viewChildren,
  effect,
  computed,
  inject,
  input,
  output,
  signal,
  type OnInit,
} from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  EMPTY,
  expand,
  finalize,
  forkJoin,
  map,
  of,
  reduce,
  switchMap,
  tap,
  type Observable,
} from 'rxjs';
import { Account } from 'core';
import { catalog, kinds, type Entry } from '../profile-forms/records';
import { createDraft, type CreateDraft, type DraftReference } from '../fork-editor/draft-api';
import { draftSelections, match, sources, type Source } from './sources';
import {
  mergeTerms,
  readEvidence,
  readJob,
  readJobs,
  readPreview,
  readVocabulary,
  settings,
  toggle,
  version,
  type Evidence,
  type Revision,
  type Vocabulary,
  type Job,
  type JobSummary,
} from './context';

function blank(): Job {
  const now = new Date();
  return {
    id: crypto.randomUUID(),
    label: '',
    role: '',
    company: null,
    date: new Date(now.getTime() - now.getTimezoneOffset() * 60000).toISOString().slice(0, 10),
    description: null,
    excludedRecords: [],
  };
}
@Component({
  imports: [ReactiveFormsModule],
  selector: 'app-source-picker',
  styleUrl: './source-picker.scss',
  templateUrl: './source-picker.html',
})
export class SourcePicker implements OnInit {
  readonly workspace = input.required<string>();
  readonly entries = input.required<readonly Entry[]>();
  readonly create = output<DraftReference>();
  readonly leave = output<void>();
  readonly dirty = output<boolean>();
  private readonly account = inject(Account);
  private readonly destroy = inject(DestroyRef);
  protected readonly busy = signal(false);
  protected readonly ready = signal(false);
  protected readonly message = signal('');
  protected readonly catalog = catalog;
  protected readonly kinds = kinds;
  protected readonly settings = settings;
  protected readonly jobs = signal<JobSummary[]>([]);
  protected readonly job = signal<Revision<Job>>({ version: 0, value: blank() });
  protected readonly form = new FormGroup({
    role: new FormControl('', {
      nonNullable: true,
      validators: [Validators.pattern(/\S/), Validators.required],
    }),
    label: new FormControl('', { nonNullable: true }),
    company: new FormControl('', { nonNullable: true }),
    date: new FormControl(this.job().value.date, {
      nonNullable: true,
      validators: Validators.required,
    }),
    description: new FormControl('', { nonNullable: true }),
  });
  protected readonly vocabulary = signal<Revision<Vocabulary>>({
    version: 0,
    value: { terms: [], tags: [] },
  });
  private readonly evidence = signal<Revision<Evidence>[]>([]);
  protected readonly rows = computed(() =>
    sources(this.entries(), this.evidence(), this.vocabulary().value),
  );
  protected readonly roles = computed(() =>
    this.rows().filter((r) => r.saved && r.kind === 'Employment'),
  );
  protected readonly projects = computed(() =>
    this.rows().filter((r) => r.saved && r.kind === 'Project'),
  );
  protected readonly linked = computed(() => {
    const links = new Map<string, Source[]>();
    for (const row of this.rows()) {
      if (row.kind !== 'Contribution' && row.kind !== 'Achievement') continue;
      for (const id of new Set([
        row.parent,
        ...row.context.value.projects,
        ...row.context.value.roles,
      ])) {
        if (!id) continue;
        const group = links.get(id) ?? [];
        group.push(row);
        links.set(id, group);
      }
    }
    return links;
  });
  protected readonly query = signal('');
  protected readonly kind = signal('');
  protected readonly scope = signal('');
  protected readonly related = signal('');
  protected readonly date = signal('');
  protected readonly selected = signal<string[]>([]);
  protected readonly excluded = signal<string[]>([]);
  protected readonly visible = computed(() =>
    this.rows().flatMap((row) => {
      const value = row.context.value;
      const related = this.related();
      if (
        (this.kind() && row.kind !== this.kind()) ||
        (this.scope() && value.setting !== this.scope()) ||
        (related && ![row.id, row.parent, ...value.roles, ...value.projects].includes(related)) ||
        (this.date() && !row.dates.some((d) => d.startsWith(this.date())))
      )
        return [];
      const reason = match(row, this.query());
      return reason ? [{ row, reason }] : [];
    }),
  );
  protected readonly included = computed(() => {
    if (this.manual()) return [];
    const picked = new Set(this.selected());
    const blocked = new Set(this.excluded());
    return this.rows().filter(
      (r) => picked.has(r.id) && !blocked.has(r.id) && !r.context.value.excluded,
    );
  });
  protected readonly counts = computed(() =>
    this.kinds.flatMap((kind) => {
      const total = this.rows().filter((r) => r.kind === kind).length;
      return total
        ? [{ kind, total, count: this.included().filter((r) => r.kind === kind).length }]
        : [];
    }),
  );
  protected readonly editing = signal<Evidence | null>(null);
  protected readonly active = computed(() =>
    this.rows().find((r) => r.id === this.editing()?.record),
  );
  protected readonly mergeTarget = signal('');
  protected readonly term = signal('');
  protected readonly name = signal('');
  protected readonly aliases = signal('');
  protected readonly targets = signal<string[]>([]);
  protected readonly preview = signal<{
    affected: string[];
    proposal: Vocabulary | null;
    action: string;
  } | null>(null);
  protected readonly toggle = toggle;
  private readonly injector = inject(Injector);
  protected readonly evidencePanel = viewChild<ElementRef<HTMLElement>>('evidencePanel');
  protected readonly tagDirty = signal(false);
  protected readonly jobDirty = signal(false);
  protected readonly mode = signal<'job' | 'general' | 'manual'>('job');
  protected readonly withoutJob = computed(() => this.mode() !== 'job');
  protected readonly manual = computed(() => this.mode() === 'manual');
  protected readonly blocks = signal(['']);
  protected readonly filledBlocks = computed(() => this.blocks().filter((text) => text.trim()));
  private readonly editors = viewChildren<ElementRef<HTMLTextAreaElement>>('original');
  protected editBlock(index: number, text: string) {
    this.blocks.update((values) =>
      values.map((value, position) => (position === index ? text : value)),
    );
  }
  protected addBlock() {
    this.blocks.update((values) => [...values, '']);
    afterNextRender(() => this.editors().at(-1)?.nativeElement.focus(), {
      injector: this.injector,
    });
  }
  protected removeBlock(index: number) {
    if (this.blocks()[index]?.trim() && !window.confirm('Remove this text block?')) return;
    this.blocks.update((values) => values.filter((_, position) => position !== index));
    afterNextRender(
      () =>
        this.editors()
          .at(Math.max(0, index - 1))
          ?.nativeElement.focus(),
      { injector: this.injector },
    );
  }
  protected selectAll(include: boolean) {
    this.selected.set(
      include
        ? this.rows()
            .filter((row) => !row.context.value.excluded)
            .map((row) => row.id)
        : [],
    );
  }

  protected readonly draftTitle = signal('');

  protected readonly creation = signal<(CreateDraft & { requestId: string }) | null>(null);
  protected readonly pending = computed(
    () =>
      this.jobDirty() ||
      this.tagDirty() ||
      !!this.editing() ||
      !!this.preview() ||
      !!this.filledBlocks().length ||
      !!this.draftTitle().trim() ||
      !!this.creation(),
  );
  constructor() {
    effect(() => this.dirty.emit(this.pending()));
  }
  protected back() {
    if (!this.pending() || window.confirm('Leave and discard this resume setup?'))
      this.leave.emit();
  }
  private readonly attempts = new Map<string, { key: string; id: string }>();

  ngOnInit() {
    this.form.valueChanges.pipe(takeUntilDestroyed(this.destroy)).subscribe(() => {
      this.message.set('');
      this.jobDirty.set(true);
    });
    this.load();
  }
  private run<T>(
    request: Observable<T>,
    accept: (value: T) => void,
    notice = '',
    failure?: (error: unknown) => string,
  ) {
    if (this.busy()) return;
    this.busy.set(true);
    this.message.set('');
    request
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (value) => {
          accept(value);
          this.message.set(notice);
        },
        error: (err: unknown) =>
          this.message.set(
            failure
              ? failure(err)
              : err instanceof HttpErrorResponse && [409, 412].includes(err.status)
                ? 'A newer version exists. Keep a copy of your changes and reopen the picker.'
                : 'Could not complete this action. Check your connection, tag names and aliases, then retry.',
          ),
      });
  }
  protected load() {
    const workspace = this.workspace();
    const seen = new Set<string>();
    const jobs = this.account.context(workspace, 'jobs').pipe(
      map(readJobs),
      expand((page) => {
        const last = page.at(-1);
        if (last && seen.has(last.id)) throw Error('Invalid cursor');
        if (last) seen.add(last.id);
        return last ? this.account.contextJobs(workspace, last.id).pipe(map(readJobs)) : EMPTY;
      }),
      reduce((all, page) => all.concat(page), [] as JobSummary[]),
    );
    this.run(
      forkJoin({
        jobs,
        evidence: this.account.context(workspace, 'evidence').pipe(map(readEvidence)),
        vocabulary: this.account.context(workspace, 'vocabulary').pipe(map(readVocabulary)),
      }),
      (data) => {
        this.jobs.set(data.jobs);
        this.evidence.set(data.evidence);
        this.vocabulary.set(data.vocabulary);
        this.selected.set(
          this.rows()
            .filter((r) => !r.context.value.excluded)
            .map((r) => r.id),
        );
        this.ready.set(true);
      },
    );
  }
  private save(
    resource: 'jobs' | 'evidence' | 'apply' | 'undo',
    expectedVersion: number,
    value?: unknown,
  ) {
    const key = JSON.stringify([resource, expectedVersion, value]);
    const previous = this.attempts.get(resource);
    const id = previous?.key === key ? previous.id : crypto.randomUUID();
    this.attempts.set(resource, { key, id });
    return this.account
      .changeContext(this.workspace(), resource, {
        requestId: id,
        expectedVersion,
        value,
      })
      .pipe(
        map((raw) => {
          if (version(raw) !== expectedVersion + 1) throw Error('Invalid confirmation');
          return expectedVersion + 1;
        }),
      );
  }
  private currentJob(): Job {
    const fields = this.form.getRawValue();
    return {
      ...fields,
      id: this.job().value.id,
      role: fields.role.trim(),
      label: fields.label.trim() || fields.role.trim(),
      company: fields.company.trim() || null,
      description: fields.description.trim() ? fields.description : null,
      excludedRecords: this.excluded(),
    };
  }
  protected openJob(select: HTMLSelectElement) {
    const id = select.value;
    // Keep the displayed selection aligned with the loaded data if the read fails.
    select.value = this.job().version ? this.job().value.id : '';
    if (id === select.value) return;
    if (!id) {
      this.resetJob({ version: 0, value: blank() });
      return;
    }
    this.run(
      this.account.context(this.workspace(), 'jobs', id).pipe(
        map(readJob),
        map((job) => {
          if (job.value.id !== id) throw Error('Unexpected job');
          return job;
        }),
      ),
      (job) => this.resetJob(job),
    );
  }
  protected resetJob(job: Revision<Job>) {
    this.message.set('');
    this.job.set(job);
    this.excluded.set(job.value.excludedRecords);
    this.form.reset(
      { ...job.value, company: job.value.company ?? '', description: job.value.description ?? '' },
      { emitEvent: false },
    );
    this.jobDirty.set(false);
  }
  protected saveJob() {
    if (this.form.invalid) return;
    const value = this.currentJob();
    this.run(
      this.save('jobs', this.job().version, value),
      (version) => this.confirmJob(value, version),
      'Private job saved.',
    );
  }
  protected exclude(id: string) {
    this.excluded.update((ids) => toggle(ids, id));
    this.message.set('');
    if (!this.withoutJob()) {
      this.form.markAsDirty();
      this.jobDirty.set(true);
    }
  }
  protected setupStatus() {
    if (this.busy()) return 'Working...';
    if (this.message()) return this.message();
    if (this.editing() || this.preview() || this.tagDirty())
      return 'Finish editing profile details to continue.';
    if (!this.withoutJob() && !this.form.valid)
      return this.form.controls.role.invalid
        ? 'Enter a target role to continue.'
        : 'Check the date in Job details.';
    if (this.withoutJob() && !this.draftTitle().trim()) return 'Enter a title to continue.';
    if (this.manual() && !this.filledBlocks().length) return 'Add text to continue.';
    const count = this.included().length + this.filledBlocks().length;
    return count === 1 ? '1 item in this draft' : count + ' items in this draft';
  }

  protected validSetup() {
    if (this.manual() && !this.filledBlocks().length) return false;
    return this.withoutJob() ? !!this.draftTitle().trim() : this.form.valid;
  }

  protected start() {
    if (this.busy() || !this.validSetup()) return;
    const attempt = this.creation();
    if (attempt) {
      this.run(
        createDraft(this.account, this.workspace(), attempt),
        (saved) => this.create.emit(saved),
        '',
        (error) => this.creationError(error),
      );
      return;
    }
    const selections = draftSelections(this.included());
    if (selections.length !== this.included().length) {
      this.message.set('Save changes to the selected records in Master profile or deselect them.');
      return;
    }
    const originalText = this.filledBlocks();
    if (
      selections.reduce(
        (count, selection) => count + selection.fields.length,
        originalText.length,
      ) > 500
    ) {
      this.message.set('Choose up to 500 fields for this resume.');
      return;
    }
    const content = { selections, originalText };
    if (this.withoutJob()) {
      this.run(
        this.createResume({ title: this.draftTitle().trim(), application: null, ...content }),
        (saved) => this.create.emit(saved),
        '',
        (error) => this.creationError(error),
      );
      return;
    }
    const value = this.currentJob();
    const savedJob =
      this.job().version && !this.jobDirty()
        ? of(this.job().version)
        : this.save('jobs', this.job().version, value).pipe(
            tap((version) => this.confirmJob(value, version)),
          );
    this.run(
      savedJob.pipe(
        switchMap((version) =>
          this.createResume({
            title: value.label,
            application: value.id,
            expectedApplicationVersion: version,
            ...content,
          }),
        ),
      ),
      (saved) => this.create.emit(saved),
      '',
      (error) => this.creationError(error),
    );
  }

  private createResume(draft: CreateDraft) {
    const request = { ...draft, requestId: crypto.randomUUID() };
    this.creation.set(request);
    return createDraft(this.account, this.workspace(), request);
  }

  private confirmJob(value: Job, version: number) {
    this.jobs.update((list) => [value, ...list.filter((job) => job.id !== value.id)]);
    this.resetJob({ value, version });
  }

  private creationError(error: unknown) {
    const status = error instanceof HttpErrorResponse ? error.status : 0;
    if ([404, 409, 412, 422].includes(status)) {
      this.creation.set(null);
      return status === 422
        ? 'Check the resume title and selected content before creating this resume.'
        : 'A source or job changed. Reopen the editor to load the latest profile and job before creating this resume.';
    }
    return this.creation()
      ? 'Creation could not be confirmed. Retry to recover the same resume.'
      : 'The private job could not be saved. Try creating the resume again.';
  }
  protected edit(row: Source) {
    this.editing.set(row.context.value);
    afterNextRender(() => this.evidencePanel()?.nativeElement.focus(), { injector: this.injector });
  }
  protected patch(change: Partial<Evidence>) {
    this.editing.update((e) => (e ? { ...e, ...change } : null));
  }
  protected setting(value: string) {
    const setting = settings.find((s) => s === value);
    if (setting) this.patch({ setting });
  }
  protected saveEvidence() {
    const value = this.editing(),
      row = this.active();
    if (!value || !row) return;
    this.run(
      this.save('evidence', row.context.version, value),
      (version) => {
        this.evidence.update((items) => [
          ...items.filter((e) => e.value.record !== value.record),
          { version, value },
        ]);
        this.editing.set(null);
      },
      'Evidence saved to the master profile.',
    );
  }
  protected choose(id: string) {
    const v = this.vocabulary().value;
    const term = v.terms.find((t) => t.id === id);
    this.tagDirty.set(false);
    this.term.set(id);
    this.mergeTarget.set('');
    this.name.set(term?.name ?? '');
    this.aliases.set(term?.aliases.join(', ') ?? '');
    this.targets.set(v.tags.filter((t) => t.term === id).map((t) => t.record));
  }
  protected review(action: 'save' | 'remove' | 'merge' | 'undo', destination = '') {
    const v = this.vocabulary().value;
    const id = this.term() || crypto.randomUUID();
    let proposal: Vocabulary | null = null;
    if (action === 'merge') proposal = mergeTerms(v, id, destination);
    if (action === 'remove')
      proposal = {
        terms: v.terms.filter((t) => t.id !== id),
        tags: v.tags.filter((t) => t.term !== id),
      };
    if (action === 'save') {
      const term = {
        id,
        name: this.name().trim(),
        aliases: this.aliases()
          .split(',')
          .map((a) => a.trim())
          .filter(Boolean),
      };
      const records = new Set(this.targets());
      const tags = v.tags.filter((t) => t.term !== id || records.has(t.record));
      for (const t of tags) if (t.term === id) records.delete(t.record);
      for (const record of records) tags.push({ record, term: id, approval: 'Entered' });
      proposal = { terms: [...v.terms.filter((t) => t.id !== id), term], tags };
    }
    const request = proposal
      ? this.account.changeContext(this.workspace(), 'preview', proposal)
      : this.account.context(this.workspace(), 'preview-undo');
    this.run(
      request.pipe(
        map(readPreview),
        map((result) => {
          if (result.version !== this.vocabulary().version)
            throw new HttpErrorResponse({ status: 412 });
          return result.affected;
        }),
      ),
      (affected) => this.preview.set({ affected, proposal, action }),
    );
  }
  protected apply() {
    const preview = this.preview();
    if (!preview) return;
    const proposal = preview.proposal;
    const save = this.save(
      proposal ? 'apply' : 'undo',
      this.vocabulary().version,
      proposal ?? undefined,
    );
    this.run(
      save.pipe(
        switchMap(() =>
          this.account.context(this.workspace(), 'vocabulary').pipe(map(readVocabulary)),
        ),
      ),
      (v) => {
        this.vocabulary.set(v);
        this.preview.set(null);
        this.choose('');
      },
      'Master tags saved. Existing drafts are unchanged.',
    );
  }
}
