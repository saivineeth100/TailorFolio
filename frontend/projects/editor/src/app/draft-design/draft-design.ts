import { NgTemplateOutlet } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  input,
  type OnInit,
  output,
  signal,
  untracked,
  viewChild,
  TemplateRef,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Account } from 'core';
import {
  Studio,
  type DesignSnapshot,
  type DraftDesign,
  type LayoutCandidate,
  type LayoutTrial,
  type NamedWrite,
  type PlacementReview,
  type StudioLibrary,
  type StudioPreview,
  type StudioWording,
  type WordingChange,
  type StudioTemplate,
  type ThemeWrite,
  type VersionKey,
} from 'design-studio';
import { forkJoin, switchMap, timer, type Observable } from 'rxjs';
import { studioApi } from './studio-api';

const previewDelayMs = 200;

@Component({
  selector: 'app-draft-design',
  imports: [NgTemplateOutlet, Studio],
  templateUrl: './draft-design.html',
  styleUrl: './draft-design.scss',
})
export class DraftDesignEditor implements OnInit {
  readonly sharedToolbar = input(false);
  readonly toolbar = viewChild<TemplateRef<unknown>>('designToolbar');
  readonly workspace = input.required<string>();
  readonly id = input.required<string>();
  readonly title = input.required<string>();
  readonly styleTarget = input<{ item: string } | null>(null);
  readonly itemNames = input<Readonly<Record<string, string>>>({});
  readonly dirtyChange = output<boolean>();
  readonly wording = input<StudioWording>();
  readonly editField = output<WordingChange>();
  readonly saveWording = output<void>();
  readonly discardWording = output<void>();
  readonly savedVersion = output<number>();
  readonly busyChange = output<boolean>();
  readonly readOnly = input(false);
  private readonly account = inject(Account);
  private readonly destroy = inject(DestroyRef);
  private readonly api = computed(() => studioApi(this.account, this.workspace(), this.id()));

  protected readonly snapshot = signal<DesignSnapshot | null>(null);
  protected readonly design = signal<DraftDesign | null>(null);
  protected readonly library = signal<StudioLibrary | null>(null);
  protected readonly savedComponent = signal<StudioLibrary['components'][number] | null>(null);
  protected readonly comparison = signal<StudioLibrary['components'][number] | null>(null);
  protected readonly review = signal<readonly PlacementReview[]>([]);
  private readonly arrangements = new Map<string, LayoutTrial>();
  protected readonly layoutTrial = signal<LayoutTrial | null>(null);
  protected readonly preview = signal<StudioPreview | null>(null);
  protected readonly previewPending = signal(false);
  protected readonly previewError = signal('');
  private readonly previewRequest = signal(0);
  protected readonly busy = signal(false);
  protected readonly status = signal('');
  protected readonly retry = signal<(() => void) | null>(null);
  protected readonly stale = signal(false);
  protected readonly future = signal<readonly LayoutCandidate[]>([]);
  protected readonly history = signal<readonly LayoutCandidate[]>([]);
  protected readonly edited = computed(
    () => !!this.design() && this.design() !== this.snapshot()?.design,
  );
  protected readonly canSave = computed(
    () => this.edited() || this.snapshot()?.reference.version === 0,
  );
  protected readonly previewMessage = computed(() => {
    if (this.stale()) return 'Reload the saved design to preview the current resume.';
    if (this.previewError()) return this.previewError();
    if (this.previewPending())
      return this.preview()
        ? 'Provisional preview. Updating the design.'
        : 'Loading design preview.';
    if (this.layoutTrial()) return 'Preview only. Apply the layout, then save your design.';
    return this.edited()
      ? 'Provisional preview of the unsaved design.'
      : 'Select text for options. Double-click editable text to type.';
  });
  protected readonly componentDirty = signal(false);
  private readonly unsaved = computed(
    () => this.edited() || this.componentDirty() || !!this.layoutTrial() || !!this.retry(),
  );

  constructor() {
    effect(() => this.dirtyChange.emit(this.unsaved()));
    effect(() => this.busyChange.emit(this.busy()));
    effect((onCleanup) => {
      const candidate = this.candidate(this.layoutTrial()?.design ?? this.design());
      const delay = this.edited() && !this.layoutTrial();
      const api = this.api();
      this.previewRequest();
      if (!candidate || this.stale()) return;
      this.previewPending.set(true);
      this.previewError.set('');
      const request = api.preview(candidate);
      const work = delay ? timer(previewDelayMs).pipe(switchMap(() => request)) : request;
      const subscription = untracked(() =>
        work.subscribe({
          next: (value) => {
            this.previewPending.set(false);
            this.preview.set(value);
          },
          error: (error: unknown) => {
            this.previewPending.set(false);
            this.preview.set(null);
            const status = error instanceof HttpErrorResponse ? error.status : 0;
            if (status === 412) this.stale.set(true);
            this.previewError.set(
              status === 422
                ? 'This layout cannot be previewed. Review the design changes or undo the last change.'
                : 'The design preview could not be loaded. Try refreshing it.',
            );
          },
        }),
      );
      onCleanup(() => subscription.unsubscribe());
    });
  }

  ngOnInit() {
    this.load();
  }

  protected load() {
    if (
      this.busy() ||
      (this.edited() && !window.confirm('Reload the saved design and discard unsaved changes?'))
    )
      return;
    this.read(forkJoin({ snapshot: this.api().open(), library: this.api().library() }), (value) => {
      this.snapshot.set(value.snapshot);
      this.design.set(value.snapshot.design);
      this.library.set(value.library);
      this.history.set([]);
      this.future.set([]);
      this.review.set([]);
      this.endTrial();
      this.stale.set(false);
      this.retry.set(null);
      this.preview.set(null);
    });
  }

  /** Content saves advance the shared version. Reopen before accepting more edits. */
  refreshAfterContentSave() {
    if (!this.unsaved()) {
      this.stale.set(true);
      this.load();
    }
  }

  protected change(design: DraftDesign) {
    this.future.set([]);
    const previous = this.design();
    if (previous) {
      const entry = { design: previous, review: this.review() };
      this.history.update((items) => [...items.slice(-49), entry]);
    }
    this.status.set('');
    this.design.set(design);
  }

  protected undo() {
    const previous = this.history().at(-1);
    const current = this.design();
    if (!previous || !current) return;
    this.future.update((items) => [...items, { design: current, review: this.review() }]);
    this.design.set(previous.design);
    this.history.update((items) => items.slice(0, -1));
    this.review.set(previous.review);
    this.status.set('Design change undone.');
  }

  protected redo() {
    const next = this.future().at(-1);
    const current = this.design();
    if (!next || !current) return;
    this.history.update((items) => [...items, { design: current, review: this.review() }]);
    this.future.update((items) => items.slice(0, -1));
    this.design.set(next.design);
    this.review.set(next.review);
    this.status.set('Design change redone.');
  }

  protected showPreview() {
    this.previewRequest.update((request) => request + 1);
  }

  protected tryLayout({ template, applyTheme }: { template: StudioTemplate; applyTheme: boolean }) {
    const candidate = this.candidate();
    if (!candidate || this.busy() || this.readOnly() || this.stale()) return;
    const arranged = this.arrangements.get(template.id);
    if (arranged) {
      this.status.set('');
      this.preview.set(null);
      this.layoutTrial.set(arranged);
      return;
    }
    this.read(
      this.api().layout({
        ...candidate,
        template: { id: template.id, version: template.version },
        applyTheme,
      }),
      (layout) => {
        this.preview.set(null);
        this.layoutTrial.set({ ...layout, name: template.name });
      },
    );
  }

  protected arrangeTrial(design: DraftDesign) {
    const current = this.layoutTrial();
    if (!current || this.busy() || this.stale() || this.readOnly()) return;
    const arranged = { ...current, design };
    if (design.template) this.arrangements.set(design.template.id, arranged);
    this.layoutTrial.set(arranged);
  }

  private endTrial() {
    this.arrangements.clear();
    this.layoutTrial.set(null);
  }

  protected applyLayout() {
    const trial = this.layoutTrial();
    if (!trial || !this.preview() || this.previewPending() || this.stale() || this.readOnly())
      return;
    this.change(trial.design);
    this.review.set(trial.review);
    this.endTrial();
    this.status.set('Layout applied. Save the design to keep it.');
  }

  protected cancelLayout() {
    this.endTrial();
    this.preview.set(null);
    this.status.set('Layout trial canceled.');
  }

  protected saveDesign() {
    const candidate = this.candidate();
    if (!candidate || !this.canSave() || this.layoutTrial() || this.stale() || this.readOnly())
      return;
    if (
      candidate.design.unplaced.length &&
      !window.confirm(
        'Items still need placement and will be missing from this resume. Save without them?',
      )
    )
      return;
    this.write(
      this.api().writeDesign({ ...candidate, requestId: crypto.randomUUID() }),
      (reference) => {
        const previous = this.snapshot();
        if (
          !previous ||
          reference.draft !== previous.reference.draft ||
          reference.version !== previous.reference.version + 1 ||
          reference.draftVersion !== candidate.expectedVersion + 1
        ) {
          this.stale.set(true);
          this.status.set('The design save could not be confirmed. Reload the saved design.');
          return;
        }
        this.snapshot.set({ ...previous, reference, design: candidate.design });
        this.stale.set(false);
        this.history.set([]);
        this.future.set([]);
        this.status.set('Design saved to this resume.');
        this.savedVersion.emit(reference.draftVersion);
      },
    );
  }

  protected storeTemplate(request: NamedWrite) {
    const candidate = this.candidate();
    if (!candidate || this.stale()) return;
    this.write(
      this.api().writeTemplate(request.previous?.id ?? crypto.randomUUID(), {
        requestId: crypto.randomUUID(),
        expectedVersion: request.previous?.version ?? 0,
        expectedDraftVersion: candidate.expectedVersion,
        design: candidate.design,
        name: request.name,
      }),
      (saved) => this.refreshLibrary('Template saved as ' + saved.name + '.'),
    );
  }

  protected storeTheme(request: ThemeWrite) {
    this.write(
      this.api().writeTheme(request.previous?.id ?? crypto.randomUUID(), {
        requestId: crypto.randomUUID(),
        expectedVersion: request.previous?.version ?? 0,
        name: request.name,
        tokens: request.tokens,
      }),
      (saved) => this.refreshLibrary('Theme saved as ' + saved.name + '.'),
    );
  }

  protected storeComponent(request: {
    target?: VersionKey;
    definition: StudioLibrary['components'][number]['definition'];
    archive?: boolean;
  }) {
    this.write(
      this.api().writeComponent(request.target?.id ?? crypto.randomUUID(), {
        requestId: crypto.randomUUID(),
        expectedVersion: request.target?.version ?? 0,
        definition: request.definition,
        archive: request.archive ?? false,
      }),
      (saved) => {
        this.savedComponent.set(saved);
        this.refreshLibrary(saved.archived ? 'Component archived.' : 'Component version saved.');
      },
    );
  }

  protected compareComponent(version: VersionKey) {
    this.read(this.api().readComponent(version.id, version.version), (previous) =>
      this.comparison.set(previous),
    );
  }

  protected reloadLibrary() {
    this.refreshLibrary('Design library refreshed.');
  }

  private candidate(design = this.design()) {
    const reference = this.snapshot()?.reference;
    return design && reference ? { design, expectedVersion: reference.draftVersion } : null;
  }

  private refreshLibrary(message: string) {
    this.read(this.api().library(), (data) => {
      this.library.set(data);
      this.status.set(message);
    });
  }

  private read<T>(work: Observable<T>, accept: (value: T) => void) {
    this.run(work, accept, false);
  }

  private write<T>(work: Observable<T>, accept: (value: T) => void) {
    this.run(work, accept, true);
  }

  private run<T>(work: Observable<T>, accept: (value: T) => void, writing: boolean) {
    if (this.busy()) return;
    this.busy.set(true);
    this.status.set(writing ? 'Saving...' : 'Loading...');
    let received = false;
    work.pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: (value) => {
        received = true;
        this.busy.set(false);
        this.retry.set(null);
        this.status.set('');
        accept(value);
      },
      complete: () => {
        if (!received) this.busy.set(false);
      },
      error: (error: unknown) => {
        this.busy.set(false);
        const status = error instanceof HttpErrorResponse ? error.status : 0;
        const body: unknown = error instanceof HttpErrorResponse ? error.error : null;
        const code = body && typeof body === 'object' && 'code' in body ? body.code : undefined;
        if (writing && (!status || status >= 500)) {
          this.retry.set(() => this.run(work, accept, true));
          this.status.set('The save could not be confirmed. Retry the same request.');
        } else {
          this.retry.set(null);
          if (status === 412) {
            this.stale.set(true);
            this.status.set(
              'A newer version exists. Reload the saved design and library before saving again.',
            );
          } else if (status === 422) {
            const details =
              typeof code === 'string' && /^[A-Z_]+$/.test(code)
                ? ' ' + code.toLowerCase().replaceAll('_', ' ') + '.'
                : '';
            this.status.set('The design could not be applied.' + details);
          } else {
            this.status.set('The design request could not be completed. Try again.');
          }
        }
      },
    });
  }
}
