import { WorkspaceHub } from './workspace-hub/workspace-hub';
import { DatePipe } from '@angular/common';
import { Account } from 'core';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  catchError,
  concatMap,
  EMPTY,
  finalize,
  from,
  ignoreElements,
  map,
  merge,
  switchMap,
  tap,
} from 'rxjs';
import { loadProfile, editFor } from './profile-forms/storage';
import { type Entry } from './profile-forms/records';
import { ProfileForms } from './profile-forms/profile-forms';
import { Component, signal, computed, inject, DestroyRef, output, effect } from '@angular/core';
import { SourcePicker } from './source-picker/source-picker';
import { DraftCover } from './draft-cover/draft-cover';
import { ForkEditor } from './fork-editor/fork-editor';
import {
  addSampleResumes,
  forkDraft,
  listDrafts,
  type DraftReference,
  type DraftSummary,
} from './fork-editor/draft-api';
import { empty, master } from './workflow';
type Screen = 'home' | 'profile' | 'fork';
@Component({
  selector: 'app-editor',
  host: { '(window:beforeunload)': 'warn($event)' },
  imports: [WorkspaceHub, DatePipe, DraftCover, ForkEditor, ProfileForms, SourcePicker],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly screen = signal<Screen>('home');
  protected readonly account = inject(Account);
  private readonly destroyRef = inject(DestroyRef);
  protected workspace = '';
  protected readonly ready = signal(false);
  protected readonly loadingProfile = signal(false);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly sampleBusy = signal(false);
  protected readonly sampleMessage = signal('');
  protected readonly savedDrafts = signal<readonly DraftSummary[]>([]);
  protected readonly savedDraft = signal('');
  protected readonly listBusy = signal(false);
  protected readonly listError = signal(false);
  protected readonly forkBase = signal('');
  protected readonly forkTitle = signal('');
  protected readonly copyBusy = signal(false);
  protected readonly copyMessage = signal('');
  protected readonly copyAttempt = signal<{
    draft: string;
    title: string;
    expectedVersion: number;
    requestId: string;
  } | null>(null);
  protected readonly profile = signal(empty);
  protected readonly changes = computed(() => this.profile().entries.filter((e) => e.requestId));

  protected readonly picking = signal(false);
  protected readonly pickerDirty = signal(false);
  protected readonly draftDirty = signal(false);
  private readonly pending = computed(
    () =>
      this.changes().length > 0 || this.pickerDirty() || this.draftDirty() || !!this.copyAttempt(),
  );
  readonly unsaved = output<boolean>();
  constructor() {
    effect(() => this.unsaved.emit(this.pending()));
    this.load();
  }

  protected warn(event: BeforeUnloadEvent) {
    if (this.pending()) event.preventDefault();
  }

  protected load() {
    this.ready.set(false);
    this.loadingProfile.set(true);
    this.account
      .workspace()
      .pipe(
        switchMap((workspace) => {
          this.workspace = workspace;
          if (this.account.directoryOpen()) {
            this.ready.set(true);
            return EMPTY;
          }
          return merge(
            loadProfile(this.account, workspace),
            this.fetchDrafts().pipe(ignoreElements()),
          );
        }),
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.loadingProfile.set(false)),
      )
      .subscribe({
        next: (entries) => {
          this.profile.set(master(entries, 1));
          this.ready.set(true);
          this.loadingProfile.set(false);
        },
        error: () => this.ready.set(false),
      });
  }

  protected loadDrafts() {
    if (this.listBusy()) return;
    this.fetchDrafts().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
  }

  private fetchDrafts() {
    this.listBusy.set(true);
    this.listError.set(false);
    const previous = this.savedDrafts();
    return listDrafts(this.account, this.workspace).pipe(
      tap((drafts) => {
        // A newly created draft can finish saving while the initial list is still paging.
        const current = this.savedDrafts();
        this.savedDrafts.set(drafts);
        if (current !== previous) {
          const original = new Set(previous);
          for (const draft of current) {
            if (!original.has(draft)) this.remember(draft);
          }
        }
      }),
      catchError(() => {
        this.listError.set(true);
        return EMPTY;
      }),
      finalize(() => this.listBusy.set(false)),
    );
  }

  protected addSamples() {
    if (this.sampleBusy()) return;
    this.sampleBusy.set(true);
    this.sampleMessage.set('Adding sample resumes...');
    addSampleResumes(this.account, this.workspace)
      .pipe(
        switchMap((drafts) =>
          loadProfile(this.account, this.workspace).pipe(map((entries) => ({ entries, drafts }))),
        ),
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.sampleBusy.set(false)),
      )
      .subscribe({
        next: ({ entries, drafts }) => {
          this.profile.set(master(entries, 1));
          this.savedDrafts.set(drafts);
          this.sampleMessage.set('Sample resumes saved. Open one to use Design Studio.');
        },
        error: (error: unknown) => {
          if (error instanceof HttpErrorResponse && error.status === 409) {
            this.sampleMessage.set('Sample resumes can be added to an empty workspace.');
            this.load();
          } else {
            this.sampleMessage.set('Could not load the sample resumes. Try adding them again.');
          }
        },
      });
  }

  protected save() {
    if (this.busy() || !this.changes().length) return;
    this.busy.set(true);
    this.message.set('');
    // Save parents first. A confirmed revision stays clean if a later write fails.
    const pending = this.changes()
      .slice()
      .sort((a, b) => Number(!!a.parentId) - Number(!!b.parentId));
    from(pending)
      .pipe(
        concatMap((entry) =>
          this.account
            .saveProfile(this.workspace, editFor(entry))
            .pipe(tap((version) => this.confirm(entry, version))),
        ),
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        error: (error: unknown) => {
          const status = error instanceof HttpErrorResponse ? error.status : 0;
          this.message.set(
            status === 412 || status === 409
              ? 'A newer version exists. Copy unsaved changes before reloading.'
              : status === 422
                ? 'Check the remaining entries and their related records.'
                : 'Save interrupted. Retry to confirm the remaining changes.',
          );
        },
      });
  }
  private confirm(entry: Entry, version: number) {
    this.profile.update((profile) =>
      master(
        profile.entries.map((e) => (e === entry ? { ...e, version, requestId: undefined } : e)),
        profile.version,
      ),
    );
  }

  protected navigate(screen: Screen) {
    this.savedDraft.set('');
    this.draftDirty.set(false);
    this.screen.set(screen);
  }
  protected closePicker() {
    this.pickerDirty.set(false);
    this.picking.set(false);
  }
  protected picked(draft: DraftReference) {
    this.closePicker();
    this.openSaved(draft.id);
  }

  protected openSaved(id: string) {
    this.savedDraft.set(id);
  }

  protected remember(draft: DraftSummary) {
    this.savedDrafts.update((items) => {
      const current = items.find((item) => item.id === draft.id);
      if (current && current.version >= draft.version) return items;
      return [...items.filter((item) => item.id !== draft.id), draft].sort((a, b) =>
        b.created.localeCompare(a.created),
      );
    });
  }

  protected chooseBase(id: string) {
    this.forkBase.set(id);
    const title = this.savedDrafts().find((draft) => draft.id === id)?.title;
    if (!title) {
      this.forkTitle.set('');
      return;
    }
    const names = new Set(this.savedDrafts().map((draft) => draft.title));
    const original = title.replace(/ copy(?: [0-9]+)?$/, '') || title;
    let name = original.slice(0, 155) + ' copy';
    for (let number = 2; names.has(name); number++) {
      const suffix = ' copy ' + number;
      name = original.slice(0, 160 - suffix.length) + suffix;
    }
    this.forkTitle.set(name);
  }

  protected readonly copySource = computed(() =>
    this.savedDrafts().find((item) => item.id === this.forkBase()),
  );
  protected beginCopy(source = this.savedDrafts()[0]?.id ?? '') {
    this.copyMessage.set('');
    this.chooseBase(source);
    this.navigate('fork');
  }

  protected copyDraft() {
    const base = this.savedDrafts().find((draft) => draft.id === this.forkBase());
    const title = this.forkTitle().trim();
    if (this.copyBusy() || this.listBusy() || !base || !title) return;
    const attempt = this.copyAttempt() ?? {
      draft: base.id,
      title,
      expectedVersion: base.version,
      requestId: crypto.randomUUID(),
    };
    this.copyAttempt.set(attempt);
    this.copyBusy.set(true);
    this.copyMessage.set('');
    const { draft, ...request } = attempt;
    forkDraft(this.account, this.workspace, draft, request)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.copyBusy.set(false)),
      )
      .subscribe({
        next: (saved) => {
          this.copyAttempt.set(null);
          this.openSaved(saved.id);
        },
        error: (error: unknown) => {
          const status = error instanceof HttpErrorResponse ? error.status : 0;
          if ([404, 409, 412, 422].includes(status)) {
            this.copyAttempt.set(null);
            this.loadDrafts();
            this.copyMessage.set(
              'The source resume changed or is unavailable. Check the source and try again.',
            );
          } else {
            this.copyMessage.set(
              'The copy could not be confirmed. Retry to recover the same copy.',
            );
          }
        },
      });
  }

  protected cancelCopy() {
    if (
      this.copyAttempt() &&
      !window.confirm('Leave without confirming whether the copy was saved?')
    )
      return;
    if (this.copyAttempt()) this.loadDrafts();
    this.copyAttempt.set(null);
    this.navigate('home');
  }
}
