import {
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  inject,
  computed,
  input,
  output,
  signal,
} from '@angular/core';
import { presentRecord, ResumePage } from 'resume-components';
import { Preview } from 'design-studio';
import { Action } from 'ui-kit';
import {
  currentSource,
  headings,
  project,
  sections,
  type Draft,
  type Profile,
  type Section,
} from '../workflow';

@Component({
  selector: 'app-workspace',
  imports: [ResumePage, Preview, Action],
  styleUrl: './workspace.scss',
  templateUrl: './workspace.html',
})
export class Workspace {
  readonly profile = input.required<Profile>();
  readonly draft = input.required<Draft>();
  readonly changed = output<Draft>();
  readonly leave = output<void>();
  protected readonly selected = signal<Section>('summary');
  protected readonly tab = signal<'Content' | 'Preview' | 'Design'>('Content');
  protected readonly views = ['Content', 'Preview', 'Design'] as const;
  protected readonly headings = headings;
  protected readonly sections = sections;
  protected readonly page = computed(() => project(this.profile(), this.draft()));
  protected readonly repairs = computed(() => [
    ...new Set(
      this.page().recordSections?.flatMap((section) =>
        section.records.flatMap((record) => {
          const repair = presentRecord(record)?.repair;
          return repair ? [section.heading + ' - Add a visible ' + repair + '.'] : [];
        }),
      ),
    ),
  ]);
  protected readonly current = computed(() =>
    currentSource(this.profile(), this.draft(), this.selected()),
  );
  protected readonly editable = computed(() => {
    const binding = this.draft().bindings[this.selected()];
    return !binding || (binding.editable && this.current() !== undefined);
  });
  protected readonly text = computed(
    () =>
      (this.editable() ? this.draft().edits[this.selected()] : undefined) ??
      this.draft().source[this.selected()],
  );
  protected readonly tailored = computed(() => this.draft().edits[this.selected()] !== undefined);

  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  protected openView(view: (typeof this.views)[number]) {
    this.tab.set(view);
    afterNextRender(
      () =>
        this.element.nativeElement.querySelector<HTMLElement>('.' + view.toLowerCase())?.focus(),
      { injector: this.injector },
    );
  }
  protected edit(value: string) {
    if (!this.editable()) return;
    const draft = this.draft();
    this.changed.emit({ ...draft, edits: { ...draft.edits, [this.selected()]: value } });
  }
  protected reset(draft: Draft) {
    const edits = { ...draft.edits };
    delete edits[this.selected()];
    this.changed.emit({ ...draft, edits });
  }
  protected title(draft: Draft, value: string) {
    this.changed.emit({ ...draft, titles: { ...draft.titles, [this.selected()]: value } });
  }
}
