import { Component, computed, input, output } from '@angular/core';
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
  selector: 'tf-section-placement',
  templateUrl: './section-placement.html',
  styleUrl: './section-placement.scss',
})
export class SectionPlacement {
  readonly design = input.required<DraftDesign>();
  readonly review = input.required<readonly PlacementReview[]>();
  readonly itemNames = input.required<Readonly<Record<string, string>>>();
  readonly selection = input<string | null>(null);
  readonly dragging = output<DesignNode | null>();
  readonly dropped = output<{ event: DragEvent; parent?: DesignNode; target: DesignNode }>();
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
      const location = this.targets().find((t) => t.node.id === parent?.id)?.label;
      return { node, parent, label, note, location };
    });
  });

  protected relocate(node: DesignNode, parent: DesignNode | undefined, destination: string) {
    const target = this.targets().find((t) => t.node.id === destination)?.node;
    if (parent === target || (destination && !target)) return;
    const original = this.design();
    const next = parent
      ? updateNode(original, parent.id, {
          children: parent.children.filter((c) => c.node !== node.id),
        })
      : original;
    this.moved.emit(target ? node.id : '');
    this.changed.emit(
      target
        ? placeDesignNode(next, node.id, target)
        : { ...next, unplaced: [...next.unplaced, node.id] },
    );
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
