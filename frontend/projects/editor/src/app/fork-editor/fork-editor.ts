import { NgTemplateOutlet } from '@angular/common';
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
  untracked,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Account } from 'core';
import {
  previewDiagnostic,
  type PreviewField,
  type StudioPreview,
  type StudioWording,
  type WordingChange,
} from 'design-studio';
import { DocumentPreview, ResumePage } from 'resume-components';
import { finalize, switchMap, tap, throwError } from 'rxjs';
import { DraftDesignEditor } from '../draft-design/draft-design';
import { studioApi } from '../draft-design/studio-api';
import { WorkspaceDialog } from '../workspace-dialog/workspace-dialog';
import { ReviewSharing } from '../review-sharing/review-sharing';
import { TailoringReview } from '../tailoring-review/tailoring-review';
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

type EditorView = 'Content' | 'Design' | 'Tailoring';

const maxCommands = 100;
const historyLimit = 100;

type PreviewState =
  | { readonly phase: 'loading' | 'failed' | 'stale' | 'unavailable' }
  | { readonly phase: 'ready'; readonly value: StudioPreview };

@Component({
  selector: 'app-fork-editor',
  imports: [
    NgTemplateOutlet,
    ResumePage,
    DocumentPreview,
    DraftDesignEditor,
    ReviewSharing,
    WorkspaceDialog,
    TailoringReview,
  ],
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
  protected readonly mode = signal<EditorView>('Design');
  private readonly reviewDialog = viewChild(ReviewSharing);

  protected closeReview() {
    if (!this.reviewDialog()?.closeReport()) this.reviewOpen.set(false);
  }

  protected readonly reviewOpen = signal(false);
  protected readonly reviewBusy = signal(false);
  protected readonly tailoringOpen = computed(() => this.mode() === 'Tailoring');
  protected readonly tailoringVisited = signal(false);
  protected readonly tailoringBusy = signal(false);
  protected readonly panelOpen = computed(() => this.designOpen() || this.tailoringOpen());
  protected readonly panelBusy = computed(() => this.reviewBusy() || this.tailoringBusy());
  protected readonly reviewBlocked = computed(
    () => this.unsaved() || this.contentUnavailable() || this.designBusy(),
  );
  protected readonly toolsOpen = signal(false);
  private readonly viewScroll = new Map<string, number>();
  private contentPageScroll = 0;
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
  protected readonly recordNames = computed(() =>
    Object.fromEntries(this.entries().map((entry) => [entry.id, caption(entry)])),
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
  protected readonly previewState = signal<PreviewState>({ phase: 'loading' });
  protected readonly paperLayout = signal(false);
  protected readonly onePageGoal = signal(false);
  private readonly previewRequest = signal(0);
  protected readonly resolvedPreview = computed(() => {
    const preview = this.previewState();
    return !this.changed() && preview.phase === 'ready' ? preview.value : null;
  });
  private readonly fields = computed(
    () => new Map(this.content()?.fields.map((field) => [fieldId(field), field])),
  );
  private readonly inspectionTargets = computed(() => {
    const targets = new Map<string, DraftField>();
    for (const reference of this.resolvedPreview()?.ownerReferences ?? []) {
      const field = this.previewField(reference.field);
      if (field && !field.hidden && !field.unavailable) targets.set(reference.handle, field);
    }
    return targets;
  });
  protected readonly selectedHandles = computed(() => {
    const handles = new Set<string>();
    if (this.mode() === 'Content' && !this.paperLayout()) {
      for (const [handle, field] of this.inspectionTargets()) {
        if (fieldId(field) === this.active()) handles.add(handle);
      }
    }
    return handles;
  });
  protected readonly inspectionLabels = computed(
    () =>
      new Map([...this.inspectionTargets()].map(([handle, field]) => [handle, this.label(field)])),
  );
  protected readonly diagnostics = computed(() => {
    const messages = new Map<string, { id: string; message: string; field?: DraftField }>();
    for (const diagnostic of this.resolvedPreview()?.diagnostics ?? []) {
      const field = this.previewField(diagnostic.field);
      const id = JSON.stringify([diagnostic.code, field ? fieldId(field) : null]);
      messages.set(id, { id, message: previewDiagnostic(diagnostic.code), field });
    }
    return [...messages.values()];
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
    () => this.contentUnavailable() || this.designDirty() || this.designBusy(),
  );
  protected readonly contentUnavailable = computed(
    () => this.busy() || !!this.attempt() || this.needsLatest() || this.conflicts().length > 0,
  );
  protected readonly designEditor = viewChild(DraftDesignEditor);
  protected readonly designOpen = computed(() => this.mode() === 'Design');
  protected readonly designVisited = signal(false);
  protected readonly designBusy = signal(false);
  protected readonly designReadOnly = computed(() => this.contentUnavailable() || this.changed());
  protected readonly designDirty = signal(false);
  protected readonly styleTarget = signal<{ item: string } | null>(null);
  private readonly unsaved = computed(
    () =>
      this.quickDirty() ||
      this.changed() ||
      this.conflicts().length > 0 ||
      !!this.attempt() ||
      this.designDirty(),
  );

  constructor() {
    effect(() => this.dirty.emit(this.unsaved()));
    effect((onCleanup) => {
      const version = this.snapshot()?.draft.version;
      this.previewRequest();
      if (!version || this.panelOpen()) return;
      const api = studioApi(this.account, this.workspace(), this.id());
      const request = untracked(() =>
        api
          .open()
          .pipe(
            switchMap(({ reference, design }) =>
              reference.draftVersion === version
                ? api.preview({ design, expectedVersion: version })
                : throwError(() => new HttpErrorResponse({ status: 412 })),
            ),
          )
          .subscribe({
            next: (value) => this.previewState.set({ phase: 'ready', value }),
            error: (error: unknown) => {
              const status = error instanceof HttpErrorResponse ? error.status : 0;
              this.previewState.set({
                phase:
                  status === 412
                    ? 'stale'
                    : [401, 403, 404].includes(status)
                      ? 'unavailable'
                      : 'failed',
              });
            },
          }),
      );
      onCleanup(() => request.unsubscribe());
    });
  }

  ngOnInit() {
    this.refresh();
  }

  protected designSaved(version: number) {
    // Design writes advance the same draft version without changing content.
    this.snapshot.update((snapshot) =>
      snapshot ? { ...snapshot, draft: { ...snapshot.draft, version } } : snapshot,
    );
    const draft = this.snapshot()?.draft;
    if (draft) this.saved.emit(draft);
  }

  protected reviewedLayout(version: number) {
    this.designSaved(version);
    this.designEditor()?.refreshAfterContentSave();
  }

  protected leaveEditor() {
    if (
      !this.busy() &&
      !this.designBusy() &&
      !this.panelBusy() &&
      (!this.unsaved() || window.confirm('Leave this resume and discard unsaved edits?'))
    )
      this.leave.emit();
  }

  protected refresh() {
    if (this.busy() || this.attempt() || this.designDirty() || this.designBusy()) return;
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
    if (snapshot.draft.version !== this.snapshot()?.draft.version && !this.designOpen())
      this.designVisited.set(false);
    this.inlineEditing.set(false);
    this.snapshot.set(snapshot);
    if (this.designOpen()) this.designVisited.set(true);
    this.retryPreview();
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
    if (
      this.busy() ||
      this.needsLatest() ||
      this.conflicts().length ||
      this.designDirty() ||
      this.designBusy()
    )
      return;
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
          if (this.designOpen()) this.designEditor()?.refreshAfterContentSave();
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
          if (this.designOpen()) this.open('Content');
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

  protected itemTitle(id: string) {
    const field = this.byItem().get(id)?.[0];
    if (field?.source) return this.recordTitle(field.source.record);
    const index = this.content()?.order.indexOf(id) ?? -1;
    return 'Text block ' + (index + 1);
  }

  protected selectById(id: string) {
    const field = this.fields().get(id);
    if (field) this.select(field);
  }

  protected select(field: DraftField) {
    this.endTyping();
    if (this.mode() === 'Content' && !this.toolsOpen()) this.contentPageScroll = window.scrollY;
    this.changeView('Content');
    this.toolsOpen.set(true);
    this.active.set(fieldId(field));
    this.focus('[data-inspector]');
  }

  protected readonly moving = signal<string | null>(null);
  protected readonly dropTarget = signal<string | null>(null);

  protected drag(event: DragEvent, id: string) {
    if (this.blocked() || !event.dataTransfer) {
      event.preventDefault();
      return;
    }
    event.dataTransfer.effectAllowed = 'move';
    event.dataTransfer.setData('application/x-tailorfolio-item', id);
    this.moving.set(id);
  }

  protected over(event: DragEvent, id: string) {
    if (!this.moving() || this.blocked()) return;
    event.preventDefault();
    this.dropTarget.set(id);
  }

  protected endDrag() {
    this.moving.set(null);
    this.dropTarget.set(null);
  }

  protected drop(event: DragEvent, position: number, button: HTMLButtonElement) {
    event.preventDefault();
    const index = this.items().findIndex((item) => item.id === this.moving());
    this.endDrag();
    if (index >= 0 && position !== index) this.move(index, position - index, button);
  }

  protected readonly quickField = signal<DraftField | null>(null);
  protected readonly quickText = signal('');
  protected readonly quickDirty = computed(() => {
    const field = this.quickField();
    return !!field && this.quickText() !== wording(field);
  });

  protected editOnPage(handle: string, dialog: HTMLDialogElement) {
    const field = this.inspectionTargets().get(handle);
    if (!field) return;
    if (this.mode() !== 'Content' || this.blocked() || typeof dialog.showModal !== 'function') {
      this.inspect(handle);
      return;
    }
    this.showField(field, dialog);
  }

  private readonly inlineEditing = signal(false);
  protected readonly studioWording = computed<StudioWording>(() => {
    const saved = new Map(
      this.snapshot()?.content.fields.map((field) => [fieldId(field), wording(field)]),
    );
    return {
      fields: (this.content()?.fields ?? [])
        .filter((field) => !field.hidden && !field.unavailable)
        .map((field) => ({
          item: field.item,
          key: field.key,
          label: this.label(field),
          value: wording(field),
          saved: saved.get(fieldId(field)) ?? wording(field),
          editable: field.allowsWording,
        })),
      pending: this.inlineEditing() && this.changed() && !this.contentUnavailable(),
      validation: this.validation(),
    };
  });

  protected editInDesign(change: WordingChange) {
    if (!this.designOpen() || this.blocked() || (this.changed() && !this.inlineEditing())) return;
    const field = this.fields().get(fieldId(change));
    if (!field?.allowsWording || field.hidden || field.unavailable || change.value.length > 16000)
      return;
    const saved = this.snapshot()?.content.fields.find(
      (entry) => fieldId(entry) === fieldId(change),
    );
    if (!saved) return;
    this.inlineEditing.set(true);
    if (change.value === wording(saved)) this.patch(field, { replacement: saved.replacement });
    else this.type(field, change.value);
  }

  protected discardWording() {
    const saved = this.snapshot()?.content;
    if (!saved || !this.studioWording().pending || this.blocked()) return;
    this.stage(saved);
    this.inlineEditing.set(false);
  }

  private showField(field: DraftField, dialog: HTMLDialogElement) {
    const target = dialog.ownerDocument.activeElement?.getBoundingClientRect();
    this.active.set(fieldId(field));
    this.quickField.set(field);
    this.quickText.set(wording(field));
    afterNextRender(
      () => {
        dialog.showModal();
        if (target) {
          dialog.style.setProperty(
            '--field-top',
            Math.max(12, Math.min(target.top - 44, window.innerHeight - dialog.offsetHeight - 16)) +
              'px',
          );
          dialog.style.setProperty(
            '--field-left',
            Math.max(12, Math.min(target.left - 16, window.innerWidth - dialog.offsetWidth - 16)) +
              'px',
          );
        }
        dialog.querySelector('textarea')?.focus();
      },
      { injector: this.injector },
    );
  }

  protected finishEdit(dialog: HTMLDialogElement, apply: boolean) {
    const field = this.quickField();
    if (apply && field && this.quickDirty()) {
      if (this.blocked() || !field.allowsWording) return;
      this.type(field, this.quickText());
      this.endTyping();
    }
    dialog.close();
    this.quickField.set(null);
    if (apply) this.focus('[data-preview]');
  }

  protected inspect(handle: string) {
    const field = this.inspectionTargets().get(handle);
    if (field) this.select(field);
  }

  protected retryPreview() {
    this.previewState.set({ phase: 'loading' });
    this.previewRequest.update((request) => request + 1);
  }

  private previewField(target: PreviewField | null | undefined) {
    return target
      ? this.fields().get(fieldId({ item: target.item.value, key: target.key.value }))
      : undefined;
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
    const title = this.itemTitle(item);
    this.stage({ ...content, order });
    this.feedback.set(title + ' moved to position ' + (index + delta + 1) + '.');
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

  protected openStyle(field: DraftField) {
    if (this.busy()) return;
    this.styleTarget.set({ item: field.item });
    this.open('Design');
  }

  protected open(mode: EditorView) {
    if (this.panelBusy()) return;
    if (mode === 'Tailoring') this.tailoringVisited.set(true);
    if (mode === 'Design') {
      if (this.busy()) return;
      this.designVisited.set(true);
    }
    if (mode !== 'Design') this.inlineEditing.set(false);
    const scroll = this.changeView(mode);
    if (scroll === undefined) return;
    afterNextRender(() => this.restoreScroll(scroll), { injector: this.injector });
    if (mode === 'Tailoring') this.focus('#tailoring-heading');
  }

  protected toggleTools() {
    if (!this.toolsOpen()) {
      this.contentPageScroll = window.scrollY;
      this.toolsOpen.set(true);
      this.focus('[data-content]');
      return;
    }
    this.toolsOpen.set(false);
    afterNextRender(
      () => {
        this.element.nativeElement
          .querySelector<HTMLElement>('[data-tools-toggle]')
          ?.focus({ preventScroll: true });
        this.restoreScroll(this.contentPageScroll);
      },
      { injector: this.injector },
    );
  }

  private changeView(mode: EditorView) {
    if (mode === this.mode()) return undefined;
    this.endTyping();
    this.viewScroll.set(this.mode(), window.scrollY);
    this.mode.set(mode);
    return this.viewScroll.get(mode) ?? 0;
  }

  private restoreScroll(top: number) {
    if (window.scrollY !== top) window.scrollTo({ top });
  }

  private focus(selector: string) {
    afterNextRender(
      () => this.element.nativeElement.querySelector<HTMLElement>(selector)?.focus(),
      { injector: this.injector },
    );
  }
}
