import { HttpErrorResponse } from '@angular/common/http';
import {
  afterNextRender,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  Injector,
  input,
  type OnInit,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Account } from 'core';
import { ResumePage } from 'resume-components';
import { finalize, switchMap, tap } from 'rxjs';
import { DraftDesignEditor } from '../draft-design/draft-design';
import { caption, catalog, type Entry } from '../profile-forms/records';
import {
  editDraft,
  preferenceKeys,
  readDraft,
  type DraftContent,
  type DraftField,
  type DraftSnapshot,
  type EditDraft,
  type Preference,
} from './draft-api';
import {
  changeField,
  changesFor,
  draftPreview,
  fieldId,
  fieldLabel,
  fieldsByItem,
  rebase,
  sameFieldContext,
  setPreference,
  wording,
  type Conflict,
} from './draft-content';

const maxCommands = 100;
const historyLimit = 100;

@Component({
  selector: 'app-fork-editor',
  imports: [ResumePage, DraftDesignEditor],
  templateUrl: './fork-editor.html',
  styleUrl: './fork-editor.scss',
})
export class ForkEditor implements OnInit {
  readonly workspace = input.required<string>();
  readonly id = input.required<string>();
  readonly entries = input.required<readonly Entry[]>();
  readonly dirty = output<boolean>();
  readonly leave = output<void>();
  readonly saved = output<DraftSnapshot['draft']>();

  private readonly account = inject(Account);
  private readonly destroy = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  protected readonly snapshot = signal<DraftSnapshot | null>(null);
  protected readonly content = signal<DraftContent | null>(null);
  protected readonly busy = signal(false);
  protected readonly feedback = signal('');
  protected readonly mode = signal<'Content' | 'Preview'>('Content');
  protected readonly active = signal('');
  protected readonly past = signal<readonly DraftContent[]>([]);
  protected readonly future = signal<readonly DraftContent[]>([]);
  protected readonly conflicts = signal<readonly Conflict[]>([]);
  protected readonly needsLatest = signal(false);
  protected readonly attempt = signal<EditDraft | null>(null);
  private confirmed = false;
  private typing = '';

  protected readonly preferences = preferenceKeys;
  protected readonly fieldId = fieldId;
  protected readonly wording = wording;
  private readonly byRecord = computed(
    () => new Map(this.entries().map((entry) => [entry.id, entry])),
  );
  private readonly byItem = computed(() => fieldsByItem(this.content()?.fields ?? []));
  protected readonly items = computed(() =>
    (this.content()?.order ?? []).map((id) => ({
      id,
      title: this.itemTitle(id),
      fields: this.byItem().get(id) ?? [],
    })),
  );
  protected readonly itemNames = computed(() =>
    Object.fromEntries(this.items().map(({ id, title }) => [id, title])),
  );
  protected readonly preferenceRecords = computed(() => {
    const ids = new Set(
      this.content()?.fields.flatMap(({ source }) => (source ? [source.record] : [])),
    );
    const preferences = this.content()?.preferences;
    if (preferences) {
      for (const key of preferenceKeys) {
        for (const id of preferences[key]) ids.add(id);
      }
    }
    return [...ids].map((id) => ({ id, name: this.recordTitle(id) }));
  });
  protected readonly selected = computed(() =>
    this.content()?.fields.find((field) => fieldId(field) === this.active()),
  );
  protected readonly page = computed(() => {
    const content = this.content();
    return content ? draftPreview(content, this.byRecord()) : undefined;
  });
  protected readonly changes = computed(() => {
    const base = this.snapshot()?.content;
    const current = this.content();
    return base && current ? changesFor(base, current) : null;
  });
  protected readonly changed = computed(() => {
    const changes = this.changes();
    return !!(changes?.commands.length || changes?.itemOrder || changes?.preferences);
  });
  protected readonly validation = computed(() => {
    const commands = this.changes()?.commands ?? [];
    if (commands.some(({ text }) => text !== undefined && (!text.trim() || text.includes('\0'))))
      return 'Enter wording or use Reset or Hide.';
    return commands.length > maxCommands
      ? 'Save up to 100 field changes at a time. Undo some changes before saving.'
      : '';
  });
  protected readonly blocked = computed(
    () => this.busy() || !!this.attempt() || this.needsLatest() || this.conflicts().length > 0,
  );
  protected readonly designOpen = signal(false);
  protected readonly designDirty = signal(false);
  private readonly unsaved = computed(
    () => this.changed() || this.conflicts().length > 0 || !!this.attempt() || this.designDirty(),
  );

  constructor() {
    effect(() => this.dirty.emit(this.unsaved()));
  }

  ngOnInit() {
    this.refresh();
  }

  protected closeDesign() {
    this.designOpen.set(false);
    this.designDirty.set(false);
    this.refresh();
    this.focus('[data-open-design]');
  }

  protected leaveEditor() {
    if (
      !this.busy() &&
      (!this.unsaved() || window.confirm('Leave this resume and discard unsaved edits?'))
    )
      this.leave.emit();
  }

  protected refresh() {
    if (this.busy() || this.attempt()) return;
    this.busy.set(true);
    this.feedback.set('');
    readDraft(this.account, this.workspace(), this.id())
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (latest) => {
          const previous = this.snapshot();
          const mine = this.content();
          if (!previous || !mine || !this.changed()) {
            this.load(latest);
            if (!previous) this.focus('[data-title]');
            return;
          }
          const merged = rebase(
            previous.content,
            mine,
            latest.content,
            (field) => this.itemTitle(field.item) + ' / ' + this.label(field),
            (order) => order.map((item) => this.itemTitle(item)).join(' / '),
          );
          this.load(latest, merged.content);
          this.needsLatest.set(false);
          this.conflicts.set(merged.conflicts);
          if (merged.conflicts.length) this.focus('[data-conflicts]');
          else this.feedback.set('Latest version loaded. Your edits are ready to save.');
        },
        error: () => this.feedback.set('Could not load the latest resume. Try again.'),
      });
  }

  private load(snapshot: DraftSnapshot, content = snapshot.content) {
    this.snapshot.set(snapshot);
    this.content.set(content);
    if (!this.selected()) {
      const first = this.items()[0]?.fields[0];
      this.active.set(first ? fieldId(first) : '');
    }
    this.past.set(content === snapshot.content ? [] : [snapshot.content]);
    this.future.set([]);
    this.typing = '';
    this.needsLatest.set(false);
    this.saved.emit(snapshot.draft);
  }

  protected save() {
    if (this.busy() || this.needsLatest() || this.conflicts().length) return;
    const pending = this.attempt();
    const changes = this.changes();
    const snapshot = this.snapshot();
    if (!pending && (!changes || !snapshot || !this.changed() || this.validation())) return;
    if (!pending && changes && snapshot) {
      this.attempt.set({
        ...changes,
        requestId: crypto.randomUUID(),
        expectedVersion: snapshot.draft.version,
      });
      this.confirmed = false;
    }
    const request = this.attempt();
    if (!request) return;
    this.busy.set(true);
    this.feedback.set('');
    const latest = () => readDraft(this.account, this.workspace(), this.id());
    const result = this.confirmed
      ? latest()
      : editDraft(this.account, this.workspace(), this.id(), request).pipe(
          tap(() => {
            this.confirmed = true;
          }),
          switchMap(latest),
        );
    result
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (updated) => {
          const working = this.content();
          const retainHistory =
            working &&
            updated.draft.version === request.expectedVersion + 1 &&
            sameFieldContext(working, updated.content);
          const past = this.past();
          const future = this.future();
          this.attempt.set(null);
          this.load(updated);
          if (retainHistory) {
            this.past.set(past);
            this.future.set(future);
          }
          this.feedback.set(
            updated.draft.version > request.expectedVersion + 1
              ? 'Saved. A newer version is now open.'
              : 'Saved.',
          );
        },
        error: (error: unknown) => {
          const status = error instanceof HttpErrorResponse ? error.status : 0;
          if (this.confirmed) {
            this.feedback.set('Saved. Retry to load the confirmed version.');
          } else if ([400, 404, 409, 412, 422].includes(status)) {
            this.attempt.set(null);
            this.needsLatest.set(true);
            this.feedback.set(
              'The resume or a source changed. Load the latest version to review your edits.',
            );
          } else {
            this.feedback.set(
              'Save could not be confirmed. Retry the same save to keep your edits.',
            );
          }
        },
      });
  }

  protected resolve(conflict: Conflict, keep: boolean) {
    const content = this.content();
    if (keep && content && conflict.applyMine) {
      this.past.update((past) => [...past, content]);
      this.content.set(conflict.applyMine(content));
    }
    this.conflicts.update((conflicts) => conflicts.filter((item) => item !== conflict));
    if (!this.conflicts().length) this.focus('[data-title]');
  }

  protected label(field: DraftField) {
    return fieldLabel(field, field.source ? this.byRecord().get(field.source.record) : undefined);
  }

  private recordTitle(record: string) {
    const entry = this.byRecord().get(record);
    return entry ? catalog[entry.kind].singular + ' / ' + caption(entry) : 'Profile record';
  }

  private itemTitle(id: string) {
    const field = this.byItem().get(id)?.[0];
    return field?.source ? this.recordTitle(field.source.record) : 'Resume-only text';
  }

  protected select(field: DraftField) {
    this.endTyping();
    this.active.set(fieldId(field));
    this.focus('[data-inspector]');
  }

  protected type(field: DraftField, value: string) {
    if (!field.allowsWording || value === wording(field)) return;
    const current = this.content();
    if (!current) return;
    const id = fieldId(field);
    this.stage(changeField(current, field, { replacement: value }), id);
  }

  protected endTyping() {
    this.typing = '';
  }

  protected patch(field: DraftField, patch: Partial<DraftField>) {
    const content = this.content();
    if (content) this.stage(changeField(content, field, patch));
  }

  protected review(field: DraftField, keep: boolean) {
    if (!field.review || (keep && (!field.allowsWording || !wording(field).trim()))) return;
    this.patch(field, {
      acceptedReview: field.review.version,
      replacement: keep ? wording(field) : null,
    });
  }

  protected move(index: number, delta: number, button: HTMLButtonElement) {
    const content = this.content();
    if (this.blocked() || !content || index + delta < 0 || index + delta >= content.order.length)
      return;
    const order = [...content.order];
    const [item] = order.splice(index, 1);
    order.splice(index + delta, 0, item);
    this.stage({ ...content, order });
    this.feedback.set(this.itemTitle(item) + ' moved to position ' + (index + delta + 1) + '.');
    afterNextRender(() => button.focus({ preventScroll: true }), { injector: this.injector });
  }

  protected choose(key: Preference, id: string, checked: boolean) {
    const content = this.content();
    if (content) this.stage(setPreference(content, key, id, checked));
  }

  private stage(next: DraftContent, typing = '') {
    const current = this.content();
    if (!current || this.blocked()) return;
    if (!typing || typing !== this.typing) {
      this.past.update((past) => [...past.slice(1 - historyLimit), current]);
    }
    this.typing = typing;
    this.future.set([]);
    this.content.set(next);
    this.feedback.set('');
  }

  protected undo() {
    const previous = this.past().at(-1);
    const current = this.content();
    if (!previous || !current || this.blocked()) return;
    this.past.update((past) => past.slice(0, -1));
    this.future.update((future) => [...future, current]);
    this.content.set(previous);
    this.endTyping();
    this.feedback.set('Change undone.');
  }

  protected redo() {
    const next = this.future().at(-1);
    const current = this.content();
    if (!next || !current || this.blocked()) return;
    this.future.update((future) => future.slice(0, -1));
    this.past.update((past) => [...past, current]);
    this.content.set(next);
    this.endTyping();
    this.feedback.set('Change redone.');
  }

  protected open(mode: 'Content' | 'Preview') {
    this.mode.set(mode);
    this.focus(mode === 'Content' ? '[data-content]' : '[data-preview]');
  }

  private focus(selector: string) {
    afterNextRender(
      () => this.element.nativeElement.querySelector<HTMLElement>(selector)?.focus(),
      { injector: this.injector },
    );
  }
}
