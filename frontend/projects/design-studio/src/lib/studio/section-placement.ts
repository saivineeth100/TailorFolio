import { NgTemplateOutlet } from '@angular/common';
import {
  Component,
  computed,
  input,
  output,
  signal,
  type TemplateRef,
  viewChild,
} from '@angular/core';
import {
  designRows,
  moveDesignNode,
  nameFor,
  placeDesignNode,
  updateNode,
  type DraftDesign,
  type DesignNode,
  type PlacementReview,
} from '../design';

@Component({
  imports: [NgTemplateOutlet],
  selector: 'tf-section-placement',
  templateUrl: './section-placement.html',
  styleUrl: './section-placement.scss',
})
export class SectionPlacement {
  readonly design = input.required<DraftDesign>();
  readonly review = input.required<readonly PlacementReview[]>();
  readonly itemNames = input.required<Readonly<Record<string, string>>>();
  readonly selection = input<string | null>(null);
  readonly handles = input<ReadonlyMap<string, string>>(new Map());
  readonly canvasTools = viewChild<TemplateRef<{ $implicit: string }>>('canvasTools');
  protected readonly dragging = signal('');
  protected readonly indicator = signal('');
  protected readonly menu = signal('');
  readonly inspect = output<string>();
  readonly moved = output<string>();
  readonly changed = output<DraftDesign>();
  private readonly rows = computed(() => designRows(this.design(), this.design().root));
  protected readonly targets = computed(() => {
    const containers = this.rows()
      .map((row) => row.node)
      .filter((node) => ['stack', 'column', 'sidebar'].includes(node.component));
    const counts = new Map<string, number>();
    return containers.map((node) => {
      const kind = node.component;
      const count = (counts.get(kind) ?? 0) + 1;
      counts.set(kind, count);
      const many = containers.filter((other) => other.component === kind).length > 1;
      const label =
        kind === 'sidebar'
          ? 'Sidebar'
          : kind === 'column'
            ? many
              ? 'Column'
              : 'Main column'
            : containers.length > 1
              ? 'Full width'
              : 'Main column';
      return { node, label: many ? label + ' ' + count : label };
    });
  });
  protected readonly sections = computed(() => {
    const ids = new Set(this.targets().map((t) => t.node.id));
    const placed = this.rows().filter(
      ({ node, parent }) =>
        parent &&
        ids.has(parent.id) &&
        (node.component === 'section' || (!!node.item && node.component !== 'about-record')),
    );
    const missing = this.design().unplaced.flatMap((id) => {
      const node = this.design().nodes.find((n) => n.id === id);
      return node ? [{ node, parent: undefined }] : [];
    });
    return [...missing, ...placed].map(({ node, parent }) => {
      const name = node.item && this.itemNames()[node.item];
      const label = node.labelKey
        ? nameFor(node.labelKey)
        : name || nameFor(node.component.replace(/-record$/, ''));
      const reason = this.review().find((entry) => entry.node === node.id)?.reason;
      const note =
        reason === 'ExtraPlacement'
          ? 'Another copy is already included.'
          : reason === 'IncompatibleComponent'
            ? 'Uses the original component.'
            : '';
      return { node, parent, label, note };
    });
  });

  protected readonly groups = computed(() =>
    this.targets().map((target) => ({
      ...target,
      rows: this.sections().filter((row) => row.parent === target.node),
    })),
  );
  protected readonly byHandle = computed(() => {
    const rows = new Map(
      this.sections()
        .filter((row) => row.parent)
        .map((row) => [row.node.id, row]),
    );
    return new Map(Array.from(this.handles(), ([handle, id]) => [handle, rows.get(id)]));
  });

  protected start(event: DragEvent, id: string) {
    this.menu.set('');
    this.dragging.set(id);
    event.dataTransfer?.setData('application/x-tailorfolio-block', id);
    if (event.dataTransfer) event.dataTransfer.effectAllowed = 'move';
  }

  protected end() {
    this.dragging.set('');
    this.indicator.set('');
  }

  protected hover(event: DragEvent, id: string, region = false) {
    if (!this.dragging() || this.dragging() === id || !(event.currentTarget instanceof HTMLElement))
      return;
    event.preventDefault();
    const rect = event.currentTarget.getBoundingClientRect();
    this.indicator.set(
      region
        ? id
        : id + (event.clientY < Math.floor(rect.top + rect.height / 2) ? ':before' : ':after'),
    );
  }

  protected drop(event: DragEvent, parent: DesignNode, anchor?: string) {
    const source = this.sections().find((row) => row.node.id === this.dragging());
    if (!source || anchor === source.node.id) return;
    event.preventDefault();
    const after = this.indicator() === anchor + ':after';
    this.end();
    this.relocate(source.node, source.parent, parent.id, anchor, after);
  }

  protected relocate(
    node: DesignNode,
    parent: DesignNode | undefined,
    destination: string,
    anchor?: string,
    after = false,
  ) {
    const target = this.targets().find((t) => t.node.id === destination)?.node;
    if ((destination && !target) || (!target && !parent) || anchor === node.id) return;
    this.menu.set('');
    const original = this.design();
    if (parent === target && !anchor) return;
    const next = parent
      ? updateNode(original, parent.id, {
          children: parent.children.filter((c) => c.node !== node.id),
        })
      : original;
    if (!target) {
      this.moved.emit('');
      this.changed.emit({ ...next, unplaced: [...next.unplaced, node.id] });
      return;
    }
    if (designRows(original, node.id).some((row) => row.node.id === target.id)) return;
    let result = parent === target ? original : placeDesignNode(next, node.id, target);
    if (anchor) {
      const children = [...(result.nodes.find((n) => n.id === destination)?.children ?? [])];
      const from = children.findIndex((c) => c.node === node.id);
      const to = children.findIndex((c) => c.node === anchor);
      if (from < 0 || to < 0) return;
      // Never move a section through a reserved header or footer slot.
      if (
        children
          .slice(Math.min(from, to), Math.max(from, to) + 1)
          .some((c) => c.slot !== children[from].slot)
      )
        return;
      const [edge] = children.splice(from, 1);
      const index = children.findIndex((c) => c.node === anchor) + Number(after);
      if (parent === target && index === from) return;
      children.splice(index, 0, edge);
      result = updateNode(result, destination, { children });
    }
    this.moved.emit(node.id);
    this.changed.emit(result);
  }
  protected readonly canMove = moveDesignNode;
  protected reorder(parent: DesignNode, id: string, delta: number, button: HTMLButtonElement) {
    const children = moveDesignNode(parent, id, delta);
    if (!children) return;
    this.moved.emit(id);
    this.changed.emit(updateNode(this.design(), parent.id, { children }));
    requestAnimationFrame(() => button.focus({ preventScroll: true }));
  }
}
