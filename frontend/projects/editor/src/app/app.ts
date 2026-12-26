import { Account } from 'core';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { concatMap, finalize, from, tap } from 'rxjs';
import { loadProfile, editFor } from './profile-forms/storage';
import { type Entry } from './profile-forms/records';
import { ProfileForms } from './profile-forms/profile-forms';
import { Component, signal, computed, inject, DestroyRef, output, effect } from '@angular/core';
import { SourcePicker } from './source-picker/source-picker';
import { Workspace } from './workspace/workspace';
import { ForkEditor } from './fork-editor/fork-editor';
import {
  forkDraft,
  listDrafts,
  type DraftReference,
  type DraftSummary,
} from './fork-editor/draft-api';
import { examples, sampleProfile } from './sample-profile';
import { empty, fork, master, type Draft } from './workflow';
type Screen = 'home' | 'create' | 'profile' | 'draft' | 'empty' | 'fork';
@Component({
  selector: 'app-editor',
  host: { '(window:beforeunload)': 'warn($event)' },
  imports: [Workspace, ForkEditor, ProfileForms, SourcePicker],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly screen = signal<Screen>('home');
  private readonly account = inject(Account);
  private readonly destroyRef = inject(DestroyRef);
  protected workspace = '';
  protected readonly ready = signal(false);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly sample = signal(false);
  protected readonly drafts = signal<readonly Draft[]>([]);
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
      !this.sample() &&
      (this.changes().length > 0 ||
        this.pickerDirty() ||
        this.draftDirty() ||
        !!this.copyAttempt()),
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
    this.busy.set(true);
    loadProfile(this.account)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: ({ workspace, entries }) => {
          this.workspace = workspace;
          this.profile.set(master(entries, 1));
          this.ready.set(true);
          this.loadDrafts();
        },
        error: () => this.ready.set(false),
      });
  }

  protected loadDrafts() {
    if (this.listBusy()) return;
    this.listBusy.set(true);
    this.listError.set(false);
    listDrafts(this.account, this.workspace)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.listBusy.set(false)),
      )
      .subscribe({
        next: (drafts) => this.savedDrafts.set(drafts),
        error: () => this.listError.set(true),
      });
  }

  protected trySample() {
    this.sample.set(true);
    this.profile.set(sampleProfile);
    this.drafts.set(examples);
  }

  protected save() {
    if (this.busy() || this.sample() || !this.changes().length) return;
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

  protected readonly current = signal<number | undefined>(undefined);
  protected readonly active = computed(() => this.drafts().find((d) => d.id === this.current()));

  protected navigate(screen: Screen, id?: number) {
    this.savedDraft.set('');
    this.draftDirty.set(false);
    this.current.set(id);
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
    this.forkTitle.set(title ? title.slice(0, 155) + ' copy' : '');
  }

  protected beginCopy() {
    this.copyMessage.set('');
    this.chooseBase(this.savedDrafts()[0]?.id ?? '');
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
  protected create(base: string, role: string, company: string, job: string) {
    const source = this.drafts().find((d) => d.id === Number(base)) ?? this.profile();
    const draft = fork(source, this.drafts().length + 1, role.trim(), company.trim(), job);
    this.drafts.update((list) => [...list, draft]);
    this.navigate('draft', draft.id);
  }
  protected update(draft: Draft) {
    this.drafts.update((list) => list.map((item) => (item.id === draft.id ? draft : item)));
  }
  protected clear() {
    this.sample.set(false);
    this.profile.set(empty);
    this.drafts.set([]);
    this.navigate('profile');
  }
}
