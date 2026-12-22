import { Account } from 'core';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { concatMap, finalize, from, tap } from 'rxjs';
import { loadProfile, editFor } from './profile-forms/storage';
import { type Entry } from './profile-forms/records';
import { ProfileForms } from './profile-forms/profile-forms';
import { Component, signal, computed, inject, DestroyRef, output, effect } from '@angular/core';
import { SourcePicker, type Selection } from './source-picker/source-picker';
import { Workspace } from './workspace/workspace';
import { empty, examples, fork, mira, master, type Draft } from './workflow';
type Screen = 'home' | 'create' | 'profile' | 'draft' | 'empty';
@Component({
  selector: 'app-editor',
  host: { '(window:beforeunload)': 'warn($event)' },
  imports: [Workspace, ProfileForms, SourcePicker],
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
  protected readonly profile = signal(empty);
  protected readonly changes = computed(() => this.profile().entries.filter((e) => e.requestId));

  protected readonly picking = signal(false);
  protected readonly pickerDirty = signal(false);
  readonly unsaved = output<boolean>();
  constructor() {
    effect(() =>
      this.unsaved.emit(!this.sample() && (this.changes().length > 0 || this.pickerDirty())),
    );
    this.load();
  }

  protected warn(event: BeforeUnloadEvent) {
    if (!this.sample() && (this.changes().length || this.pickerDirty())) event.preventDefault();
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
        },
        error: () => this.ready.set(false),
      });
  }

  protected trySample() {
    this.sample.set(true);
    this.profile.set(mira);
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
    this.current.set(id);
    this.screen.set(screen);
  }
  protected closePicker() {
    this.pickerDirty.set(false);
    this.picking.set(false);
  }
  protected picked({ job, content }: Selection) {
    const draft = {
      ...fork(
        { ...this.profile(), values: content.values },
        this.drafts().length + 1,
        job.role,
        job.company ?? '',
        job.description ?? '',
      ),
      extra: content.extra,
      recordIds: content.recordIds,
      label: job.label,
      jobId: job.id,
    };
    this.closePicker();
    this.drafts.update((list) => [...list, draft]);
    this.navigate('draft', draft.id);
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
