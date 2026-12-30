import { Component, computed, effect, input, output, signal } from '@angular/core';
import { DocumentPreview, type DocumentElement, type ResumeDocument } from 'resume-components';
import {
  nameFor,
  type ComponentBlock,
  type ComponentRecipe,
  type Primitive,
  type StudioComponent,
  type StudioLibrary,
  type VersionKey,
} from '../design';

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
  protected readonly authoring = signal(false);
  protected readonly target = signal<VersionKey | undefined>(undefined);
  protected readonly name = signal('');
  protected readonly kind = signal('');
  protected readonly search = signal('');
  protected readonly recordKind = computed(
    () => this.kind() || this.library().records[0]?.kind || '',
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
  protected readonly sample = computed<ResumeDocument>(() => ({
    page: {},
    destinations: [],
    root: {
      handle: 'sample',
      role: 'Article',
      style: {},
      children: this.blocks().map((block, index): DocumentElement => ({
        handle: String(index),
        style: {},
        role:
          block.id === 'heading'
            ? 'Heading'
            : block.id === 'spacer'
              ? 'Space'
              : block.id === 'bullet-list'
                ? 'List'
                : 'Text',
        level: 3,
        text: block.id === 'bullet-list' ? undefined : this.sampleText(block),
        children:
          block.id === 'bullet-list'
            ? [
                {
                  handle: index + '-item',
                  role: 'ListItem',
                  text: this.sampleText(block),
                  style: {},
                  children: [],
                },
              ]
            : [],
      })),
    },
  }));

  constructor() {
    effect(() => {
      const saved = this.saved();
      const target = this.target();
      if (saved && target?.id === saved.id && saved.version > target.version) {
        this.target.set(saved);
        this.authoring.set(false);
      }
    });
  }

  protected edit(component?: StudioComponent, duplicate = false) {
    this.authoring.set(true);
    this.target.set(duplicate ? undefined : component);
    this.name.set(component ? component.definition.name + (duplicate ? ' copy' : '') : '');
    this.kind.set(component?.definition.recordKind ?? this.recordKind());
    this.search.set('');
    this.blocks.set(component?.definition.blocks ?? []);
  }

  protected selectKind(kind: string) {
    this.kind.set(kind);
    this.search.set('');
    this.blocks.set([]);
  }

  protected primitive(id: string, version: number): Primitive | undefined {
    return this.available().find((block) => block.id === id && block.version === version);
  }

  protected add(id: string) {
    const primitive = this.available().find((choice) => choice.id === id);
    if (!primitive || (this.authoring() && this.blocks().length >= 32)) return;
    if (!this.authoring()) this.edit();
    const slots = Object.fromEntries(
      primitive.slots.flatMap((slot) => {
        const first = slot.choices[0];
        return (slot.required || primitive.slots.length === 1) && first ? [[slot.name, first]] : [];
      }),
    );
    this.blocks.update((items) => [...items, { id, version: primitive.version, slots }]);
  }

  protected bind(index: number, name: string, field: string) {
    this.blocks.update((items) =>
      items.map((block, position) => {
        if (position !== index) return block;
        const choice = this.primitive(block.id, block.version)
          ?.slots.find((slot) => slot.name === name)
          ?.choices.find((binding) => binding.field === field);
        const slots = { ...block.slots };
        if (choice) slots[name] = choice;
        else delete slots[name];
        return { ...block, slots };
      }),
    );
  }

  protected move(index: number, offset: number) {
    const next = [...this.blocks()];
    if (!next[index + offset]) return;
    [next[index], next[index + offset]] = [next[index + offset], next[index]];
    this.blocks.set(next);
  }

  protected remove(index: number) {
    this.blocks.update((items) => items.filter((_, position) => position !== index));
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

  private sampleText(block: ComponentBlock) {
    return Object.values(block.slots)
      .map((slot) => 'Sample ' + nameFor(slot.field).toLowerCase())
      .join(' / ');
  }
}
