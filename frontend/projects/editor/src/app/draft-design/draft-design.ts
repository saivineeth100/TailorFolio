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
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Account } from 'core';
import {
  Studio,
  type DesignSnapshot,
  type DraftDesign,
  type NamedWrite,
  type PlacementReview,
  type StudioLibrary,
  type StudioPreview,
  type ThemeWrite,
  type VersionKey,
} from 'design-studio';
import { forkJoin, switchMap, timer, type Observable } from 'rxjs';
import { studioApi } from './studio-api';

const previewDelayMs = 200;

@Component({
  selector: 'app-draft-design',
  imports: [Studio],
  templateUrl: './draft-design.html',
  styleUrl: './draft-design.scss',
})
export class DraftDesignEditor implements OnInit {
  readonly workspace = input.required<string>();
  readonly id = input.required<string>();
  readonly title = input.required<string>();
  readonly itemNames = input<Readonly<Record<string, string>>>({});
  readonly dirtyChange = output<boolean>();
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
  protected readonly preview = signal<StudioPreview | null>(null);
  protected readonly previewPending = signal(false);
  protected readonly previewError = signal('');
  private readonly previewRequest = signal(0);
  protected readonly busy = signal(false);
  protected readonly status = signal('');
  protected readonly retry = signal<(() => void) | null>(null);
  protected readonly stale = signal(false);
  protected readonly history = signal<readonly DraftDesign[]>([]);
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
    return this.edited() ? 'Provisional preview of the unsaved design.' : 'Private design preview.';
  });
  private readonly unsaved = computed(() => this.edited() || !!this.retry());

  constructor() {
    effect(() => this.dirtyChange.emit(this.unsaved()));
    effect(() => this.busyChange.emit(this.busy()));
    effect((onCleanup) => {
      const candidate = this.candidate();
      const delay = this.edited();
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
      this.review.set([]);
      this.stale.set(false);
      this.retry.set(null);
      this.preview.set(null);
    });
  }

  protected change(design: DraftDesign) {
    const previous = this.design();
    if (previous) this.history.update((items) => [...items.slice(-49), previous]);
    this.design.set(design);
  }

  protected undo() {
    const previous = this.history().at(-1);
    if (!previous) return;
    this.design.set(previous);
    this.history.update((items) => items.slice(0, -1));
    this.review.set([]);
  }

  protected showPreview() {
    this.previewRequest.update((request) => request + 1);
  }

  protected applyLayout({ template, applyTheme }: { template: VersionKey; applyTheme: boolean }) {
    const candidate = this.candidate();
    if (!candidate) return;
    this.read(this.api().layout({ ...candidate, template, applyTheme }), ({ design, review }) => {
      this.change(design);
      this.review.set(review);
    });
  }

  protected saveDesign() {
    const candidate = this.candidate();
    if (!candidate || !this.canSave() || this.stale() || this.readOnly()) return;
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

  private candidate() {
    const design = this.design();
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
