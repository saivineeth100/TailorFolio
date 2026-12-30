import {
  Component,
  computed,
  effect,
  input,
  output,
  signal,
  model,
  afterNextRender,
  inject,
  Injector,
  ElementRef,
} from '@angular/core';
import { DocumentPreview, type DocumentElement, type ResumeDocument } from 'resume-components';
import {
  nameFor,
  type DesignNode,
  type DesignItem,
  type StudioWording,
  type StudioPreview,
  type ComponentBlock,
  type ComponentRecipe,
  type Primitive,
  type StudioComponent,
  type StudioLibrary,
  type VersionKey,
} from '../design';

interface Snapshot {
  readonly blocks: readonly ComponentBlock[];
  readonly active: number;
}

export interface ComponentWrite {
  readonly target?: VersionKey;
  readonly definition: ComponentRecipe;
  readonly archive?: boolean;
}

@Component({
  selector: 'tf-component-authoring',
  imports: [DocumentPreview],
  templateUrl: './component-authoring.html',
  styleUrl: './component-authoring.scss',
})
export class ComponentAuthoring {
  readonly library = input.required<StudioLibrary>();
  readonly saved = input<StudioComponent | null>(null);
  readonly comparison = input<StudioComponent | null>(null);
  readonly readVersion = output<VersionKey>();
  readonly write = output<ComponentWrite>();
  readonly authoring = model(false);
  readonly items = input<readonly DesignItem[]>([]);
  readonly nodes = input<readonly DesignNode[]>([]);
  readonly preview = input<StudioPreview | null>(null);
  readonly wording = input<StudioWording>();
  readonly selection = input('');
  readonly filter = input('');
  protected readonly savedRecipes = computed(() =>
    this.library().components.filter((component) =>
      component.definition.name.toLowerCase().includes(this.filter().trim().toLowerCase()),
    ),
  );
  protected readonly sampleValues = signal(new Map<string, string>());
  protected changeSample(key: string, value: string) {
    this.sampleValues.update((previous) => new Map(previous).set(key, value));
  }
  protected fieldText(key: string) {
    const source = this.source();
    if (source) return source.values.get(key) || 'Field unavailable';
    return this.sampleValues().get(key) ?? 'Sample ' + nameFor(key).toLowerCase();
  }

  readonly exit = output<void>();
  readonly dirty = output<boolean>();
  protected readonly active = signal(0);
  protected readonly selected = computed(() => this.blocks()[this.active()]);
  protected readonly showLayers = signal(false);
  protected readonly inspect = signal(false);
  protected readonly zoom = signal(100);
  protected readonly context = signal(false);
  protected readonly clean = signal(false);
  protected readonly record = signal('');
  protected readonly drag = signal<string | number | null>(null);
  protected readonly insertion = signal(-1);
  protected readonly history = signal<readonly Snapshot[]>([]);
  protected readonly future = signal<readonly Snapshot[]>([]);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly baseline = signal('');
  private readonly signature = computed(() => JSON.stringify([this.name(), this.blocks()]));
  private readonly changed = computed(
    () => this.authoring() && this.signature() !== this.baseline(),
  );
  // Match a record by placement identity. Display text is not unique across records.
  protected readonly sources = computed(() => {
    const preview = this.preview();
    const articles = new Map<string, DocumentElement>();
    const itemsByNode = new Map(this.nodes().map((node) => [node.id, node.item]));
    const itemsByHandle = new Map(
      preview?.ownerReferences.map((ref) => [
        ref.handle,
        ref.node && itemsByNode.get(ref.node.value),
      ]),
    );
    function visit(element: DocumentElement) {
      const id = itemsByHandle.get(element.handle);
      if (id && element.role === 'Article' && !articles.has(id)) articles.set(id, element);
      element.children.forEach(visit);
    }
    if (preview) visit(preview.owner.root);
    const fields = new Map<string, Map<string, string>>();
    for (const field of this.wording()?.fields ?? []) {
      const values = fields.get(field.item) ?? new Map<string, string>();
      values.set(field.key, field.value);
      fields.set(field.item, values);
    }
    return this.items()
      .filter((item) => item.kind?.toLowerCase() === this.recordKind().toLowerCase())
      .flatMap((item) => {
        const values = fields.get(item.id);
        if (!values) return [];
        const label = [...values.values()].filter(Boolean).slice(0, 2).join(' / ').slice(0, 76);
        return [{ id: item.id, label, values, article: articles.get(item.id) }];
      });
  });
  protected readonly source = computed(() =>
    this.sources().find((item) => item.id === this.record()),
  );
  protected readonly inResume = computed(
    () => this.context() && this.blocks().length > 0 && !!this.source()?.article,
  );
  protected readonly documents = computed(() =>
    this.sample().root.children.map((root) => ({ root, page: {}, destinations: [] })),
  );
  protected readonly contextual = computed(() => {
    const preview = this.preview()?.owner;
    const article = this.source()?.article;
    if (!preview || !article || !this.inResume()) return null;
    const children = this.sample().root.children;
    function replace(node: DocumentElement): DocumentElement {
      if (node === article) return { ...node, presentation: null, variant: null, children };
      return node.children.length ? { ...node, children: node.children.map(replace) } : node;
    }
    return { ...preview, root: replace(preview.root) };
  });
  protected readonly dropHandles = computed(
    () => new Set(this.drag() === null ? [] : this.labels().keys()),
  );
  protected insertAfter(handle: string) {
    const index = this.blocks().findIndex((block, i) => this.handle(i, block) === handle);
    if (index >= 0) this.place(index + 1);
  }
  protected readonly labels = computed(
    () =>
      new Map(this.blocks().map((block, index) => [this.handle(index, block), nameFor(block.id)])),
  );
  protected readonly highlight = computed(
    () => new Set(this.selected() ? [this.handle(this.active(), this.selected())] : []),
  );
  private handle(index: number, block: ComponentBlock) {
    return 'component-preview-' + index + (block.id === 'bullet-list' ? '-item' : '');
  }
  protected pickHandle(handle: string) {
    const index = this.blocks().findIndex((block, i) => this.handle(i, block) === handle);
    if (index >= 0) this.pick(index);
  }
  protected pick(index: number) {
    this.showLayers.set(false);
    this.active.set(index);
    this.inspect.set(true);
    this.reveal();
  }
  protected reveal() {
    afterNextRender(
      () => {
        const host = this.host.nativeElement;
        for (const selector of [
          '.layers .current',
          '.stage .current',
          '.stage .selected-text',
          '.stage .highlighted',
        ]) {
          const element = host.querySelector(selector);
          const pane = element?.closest('.layers,.stage');
          if (!element || !pane) continue;
          const bounds = pane.getBoundingClientRect();
          const item = element.getBoundingClientRect();
          const toolbar = pane.querySelector('.view-controls')?.clientHeight ?? 0;
          if (item.top < bounds.top + toolbar || item.bottom > bounds.bottom)
            pane.scrollTop +=
              item.top - bounds.top - Math.max(toolbar, (bounds.height - item.height) / 2);
        }
      },
      { injector: this.injector },
    );
  }
  protected close() {
    if (this.changed() && !window.confirm('Discard unsaved component changes?')) return;
    this.authoring.set(false);
    this.exit.emit();
  }
  private snapshot(): Snapshot {
    return { blocks: this.blocks(), active: this.active() };
  }
  private update(blocks: readonly ComponentBlock[], index: number) {
    this.history.update((list) => [...list.slice(-49), this.snapshot()]);
    this.future.set([]);
    this.blocks.set(blocks);
    this.pick(Math.max(0, Math.min(index, blocks.length - 1)));
    if (!blocks.length) this.inspect.set(false);
  }
  protected travel(redo: boolean) {
    const from = redo ? this.future : this.history;
    const to = redo ? this.history : this.future;
    const step = from().at(-1);
    if (!step) return;
    to.update((list) => [...list, this.snapshot()]);
    from.update((list) => list.slice(0, -1));
    this.blocks.set(step.blocks);
    this.pick(step.active);
    if (!step.blocks.length) this.inspect.set(false);
  }
  protected startDrag(event: DragEvent, source: string | number) {
    this.drag.set(source);
    event.dataTransfer?.setData('application/x-tailorfolio-element', String(source));
  }
  protected hover(event: DragEvent, index: number) {
    if (this.drag() === null) return;
    event.preventDefault();
    event.stopPropagation();
    const box = (event.currentTarget as HTMLElement).getBoundingClientRect();
    this.insertion.set(index + (event.clientY > box.top + box.height / 2 ? 1 : 0));
  }
  protected drop(event: DragEvent) {
    const source = this.drag();
    if (source === null) return;
    event.preventDefault();
    event.stopPropagation();
    this.place(this.insertion() < 0 ? this.blocks().length : this.insertion());
  }
  private place(target: number) {
    const source = this.drag();
    if (source === null) return;
    this.endDrag();
    if (typeof source === 'string') this.add(source, target);
    else this.move(source, target - source - (source < target ? 1 : 0));
  }
  protected endDrag() {
    this.drag.set(null);
    this.insertion.set(-1);
  }
  protected duplicate(index: number) {
    if (this.blocks().length >= 32) return;
    const blocks = [...this.blocks()];
    blocks.splice(index + 1, 0, blocks[index]);
    this.update(blocks, index + 1);
  }
  protected readonly target = signal<VersionKey | undefined>(undefined);
  protected readonly name = signal('');
  protected readonly kind = signal('');
  protected readonly search = signal('');
  protected readonly recordKind = computed(
    () =>
      this.kind() ||
      this.library().records.find(
        (record) => record.kind === this.items().find((item) => item.id === this.selection())?.kind,
      )?.kind ||
      this.library().records[0]?.kind ||
      '',
  );
  protected readonly matches = computed(() =>
    this.available().filter((block) =>
      nameFor(block.id).toLowerCase().includes(this.search().trim().toLowerCase()),
    ),
  );
  protected readonly blocks = signal<readonly ComponentBlock[]>([]);
  protected readonly nameFor = nameFor;
  protected readonly currentVersion = computed(() => {
    const previous = this.comparison();
    return previous
      ? this.library().components.find((component) => component.id === previous.id)
      : undefined;
  });
  protected readonly available = computed(
    () =>
      this.library().records.find((choice) => choice.kind === this.recordKind())?.primitives ?? [],
  );
  protected readonly ready = computed(
    () =>
      !!this.name().trim() &&
      !!this.kind() &&
      this.blocks().length > 0 &&
      this.blocks().every((block) => {
        const primitive = this.primitive(block.id, block.version);
        return (
          primitive?.slots.every((slot) => !slot.required || !!block.slots[slot.name]) &&
          (primitive.slots.length === 0 || Object.keys(block.slots).length > 0)
        );
      }),
  );
  // Only the preview reads record values. The saved recipe contains slot selectors.
  protected readonly sample = computed<ResumeDocument>(() => ({
    page: {},
    destinations: [],
    root: {
      handle: 'sample',
      role: 'Article',
      style: this.source()?.article?.style ?? {},
      children: this.blocks().map((block, index) => this.fragment(block, index)),
    },
  }));
  private fragment(block: ComponentBlock, index: number): DocumentElement {
    const style = this.source()?.article?.style ?? {};
    const handle = 'component-preview-' + index;
    const element = { style, handle, children: [] };
    const text = this.sampleText(block);
    switch (block.id) {
      case 'spacer':
        return { ...element, role: 'Space' };
      case 'heading':
        return { ...element, role: 'Heading', level: 3, text };
      case 'bullet-list':
        return {
          ...element,
          role: 'List',
          children: text
            .split('\n')
            .filter((line) => line.trim())
            .map((line, i) => ({
              handle: i === 0 ? this.handle(index, block) : handle + '-item-' + i,
              role: 'ListItem',
              children: [],
              text: line,
              style,
            })),
        };
      default:
        return { ...element, role: 'Text', text };
    }
  }

  constructor() {
    effect(() => this.dirty.emit(this.changed()));
    effect(() => {
      const saved = this.saved();
      const target = this.target();
      if (this.authoring() && saved && target?.id === saved.id && saved.version > target.version) {
        this.target.set(saved);
        this.authoring.set(false);
      }
    });
  }

  edit(component?: StudioComponent, duplicate = false) {
    this.sampleValues.set(new Map());
    this.history.set([]);
    this.future.set([]);
    this.active.set(0);
    this.inspect.set(false);
    this.showLayers.set(false);
    this.context.set(false);
    this.clean.set(false);
    this.zoom.set(100);
    this.authoring.set(true);
    this.target.set(duplicate ? undefined : component);
    this.name.set(component ? component.definition.name + (duplicate ? ' copy' : '') : '');
    const selected = this.items().find((item) => item.id === this.selection());
    const kind =
      component?.definition.recordKind ?? (this.kind() || selected?.kind || this.recordKind());
    this.kind.set(
      this.library().records.find((record) => record.kind.toLowerCase() === kind.toLowerCase())
        ?.kind ?? this.recordKind(),
    );
    this.record.set(this.sources().find((source) => source.id === this.selection())?.id ?? '');
    this.search.set('');
    this.blocks.set(component?.definition.blocks ?? []);
    this.baseline.set(this.signature());
    afterNextRender(
      () =>
        this.host.nativeElement
          .querySelector<HTMLInputElement>('header input')
          ?.focus({ preventScroll: true }),
      { injector: this.injector },
    );
  }

  protected selectKind(kind: string) {
    this.kind.set(kind);
    this.sampleValues.set(new Map());
    this.record.set('');
    this.context.set(false);
    this.history.set([]);
    this.future.set([]);
    this.search.set('');
    this.blocks.set([]);
  }

  protected primitive(id: string, version: number): Primitive | undefined {
    return this.available().find((block) => block.id === id && block.version === version);
  }

  protected add(id: string, index = this.blocks().length) {
    const primitive = this.available().find((choice) => choice.id === id);
    if (!primitive || (this.authoring() && this.blocks().length >= 32)) return;
    if (!this.authoring()) {
      this.edit();
      index = 0;
    }
    const slots = Object.fromEntries(
      primitive.slots.flatMap((slot) => {
        const first = slot.choices[0];
        return (slot.required || primitive.slots.length === 1) && first ? [[slot.name, first]] : [];
      }),
    );
    const next = [...this.blocks()];
    next.splice(index, 0, { id, version: primitive.version, slots });
    this.update(next, index);
  }

  protected bind(index: number, name: string, field: string) {
    this.update(
      this.blocks().map((block, position) => {
        if (position !== index) return block;
        const choice = this.primitive(block.id, block.version)
          ?.slots.find((slot) => slot.name === name)
          ?.choices.find((binding) => binding.field === field);
        const slots = { ...block.slots };
        if (choice) slots[name] = choice;
        else delete slots[name];
        return { ...block, slots };
      }),
      index,
    );
  }

  protected move(index: number, offset: number) {
    const next = [...this.blocks()];
    if (!offset || !next[index + offset]) return;
    const [block] = next.splice(index, 1);
    next.splice(index + offset, 0, block);
    this.update(next, index + offset);
  }
  protected remove(index: number) {
    this.update(
      this.blocks().filter((_, i) => i !== index),
      index,
    );
  }

  protected save() {
    if (!this.ready()) return;
    const target = this.target() ?? { id: crypto.randomUUID(), version: 0 };
    this.target.set(target);
    this.write.emit({
      target,
      definition: {
        schemaVersion: 1,
        name: this.name().trim(),
        recordKind: this.kind(),
        blocks: this.blocks(),
      },
    });
  }

  protected archive(component: StudioComponent) {
    this.write.emit({ target: component, definition: component.definition, archive: true });
  }

  protected compare(component: StudioComponent, version: number) {
    if (Number.isInteger(version) && version > 0 && version < component.version) {
      this.readVersion.emit({ id: component.id, version });
    }
  }

  protected describe(recipe: ComponentRecipe) {
    return recipe.blocks.map((block) => {
      const bindings = Object.entries(block.slots).map(
        ([slot, value]) => nameFor(slot) + ' / ' + nameFor(value.field),
      );
      return [nameFor(block.id), ...bindings].join(' / ');
    });
  }

  protected bindings(block: ComponentBlock) {
    return Object.values(block.slots)
      .map((slot) => nameFor(slot.field))
      .join(' / ');
  }
  private sampleText(block: ComponentBlock) {
    const slots = block.slots;
    if (block.id === 'link' && slots['label']) return this.fieldText(slots['label'].field);
    const names =
      block.id === 'date-range'
        ? ['start', 'end']
        : block.id === 'contact-item'
          ? ['label', 'value']
          : Object.keys(slots);
    return (
      names
        .filter((name) => slots[name])
        .map((name) => this.fieldText(slots[name].field))
        .join(block.id === 'date-range' ? ' - ' : ' / ') || 'Choose a field'
    );
  }
}
