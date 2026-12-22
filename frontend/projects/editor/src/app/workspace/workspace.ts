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
import { ResumePage } from 'resume-components';
import { Preview } from 'design-studio';
import { Action } from 'ui-kit';
import { headings, project, sections, type Draft, type Profile, type Section } from '../workflow';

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
  protected readonly text = computed(
    () => this.draft().edits[this.selected()] ?? this.draft().source[this.selected()],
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
