import type { ResumeDocument, StyleMap } from 'resume-components';

export interface VersionKey {
  readonly id: string;
  readonly version: number;
}

export interface DesignChild {
  readonly node: string;
  readonly slot?: number | null;
}

export interface RecordStyleDefault {
  readonly component: VersionKey;
  readonly variant: string;
}

export interface DesignNode {
  readonly id: string;
  readonly component: string;
  readonly componentVersion: number;
  readonly children: readonly DesignChild[];
  readonly item?: string | null;
  readonly placement?: string | null;
  readonly fields?: Readonly<Record<string, string>> | null;
  readonly variant?: string | null;
  readonly sectionDefault?: RecordStyleDefault | null;
  readonly linkKey?: string | null;
  readonly labelKey?: string | null;
  readonly columnWeight?: number | null;
  readonly scope?: { readonly preset: VersionKey | null; readonly replace: boolean } | null;
  readonly overrides?: StyleMap | null;
}

export interface DraftDesign {
  readonly schema: 1;
  readonly root: string;
  readonly nodes: readonly DesignNode[];
  readonly unplaced: readonly string[];
  readonly template?: VersionKey | null;
  readonly theme?: VersionKey | null;
  readonly overrides?: StyleMap | null;
  readonly pageOverrides?: StyleMap | null;
  readonly captions?: readonly {
    readonly placement: string;
    readonly field: string;
    readonly text?: string | null;
    readonly hidden: boolean;
    readonly locked: boolean;
  }[];
}

export interface DesignReference {
  readonly draft: string;
  readonly draftVersion: number;
  readonly version: number;
}

export interface DesignItem {
  readonly id: string;
  readonly kind: string | null;
  readonly fields: readonly string[];
}

export interface StudioWording {
  readonly fields: readonly {
    readonly item: string;
    readonly key: string;
    readonly label: string;
    readonly value: string;
    readonly saved: string;
    readonly editable: boolean;
  }[];
  readonly pending: boolean;
  readonly validation: string;
}

export interface WordingChange {
  readonly item: string;
  readonly key: string;
  readonly value: string;
}

export interface DesignSnapshot {
  readonly reference: DesignReference;
  readonly design: DraftDesign;
  readonly items: readonly DesignItem[];
}

export interface NamedVersion extends VersionKey {
  readonly name: string;
}
export interface StudioTheme extends NamedVersion {
  readonly tokens: StyleMap;
}

export interface SlotBinding {
  readonly field: string;
  /** An omitted flag leaves the bound field read-only. */
  readonly editable?: boolean;
}

export interface ComponentBlock extends VersionKey {
  readonly slots: Readonly<Record<string, SlotBinding>>;
}

export interface ComponentRecipe {
  readonly schemaVersion: 1;
  readonly name: string;
  readonly recordKind: string;
  readonly blocks: readonly ComponentBlock[];
}

export interface StudioComponent extends VersionKey {
  readonly archived: boolean;
  readonly definition: ComponentRecipe;
}

export interface Primitive extends VersionKey {
  readonly slots: readonly {
    readonly name: string;
    readonly required: boolean;
    readonly choices: readonly Required<SlotBinding>[];
  }[];
}

export interface RecordChoice {
  readonly kind: string;
  readonly component: string;
  readonly componentVersion: number;
  readonly name: string;
  readonly styleScopeLabel?: string | null;
  readonly variants: readonly {
    readonly id: string;
    readonly label: string;
    readonly hasRule?: boolean;
  }[];
  readonly primitives: readonly Primitive[];
}

export interface StudioTemplate extends NamedVersion {
  readonly saved: boolean;
  readonly hasSuggestedTheme: boolean;
  readonly sample?: ResumeDocument | null;
}

export interface LayoutCandidate {
  readonly design: DraftDesign;
  readonly review: readonly PlacementReview[];
}

export interface LayoutTrial extends LayoutCandidate {
  readonly name: string;
}

export interface StudioLibrary {
  readonly templates: readonly StudioTemplate[];
  readonly themes: readonly StudioTheme[];
  readonly components: readonly StudioComponent[];
  readonly records: readonly RecordChoice[];
  readonly fonts: readonly VersionKey[];
}

export interface PlacementReview {
  readonly node: string;
  readonly reason: string;
}

export interface StudioPreview {
  readonly owner: ResumeDocument;
  readonly ownerReferences: readonly {
    handle: string;
    node?: { value: string } | null;
    field?: PreviewField | null;
  }[];
  readonly diagnostics: readonly { code: string; field?: PreviewField | null }[];
}

export interface PreviewField {
  readonly item: { readonly value: string };
  readonly key: { readonly value: string };
}

export function previewDiagnostic(code: string) {
  switch (code) {
    case 'SOURCE_CHANGED':
      return 'A profile value changed. Review the accepted wording and the current source.';
    case 'SOURCE_UNAVAILABLE':
      return 'A selected source is unavailable. Review the field in the resume content.';
    case 'SLOT_UNPLACED':
      return 'Selected content is unplaced. Review it in the design studio.';
    case 'RECIPIENT_APPROVAL_REQUIRED':
      return 'A manual-only field needs approval before it can appear in recipient output.';
    case 'REQUIRED_FIELD_MISSING':
      return 'A component is missing a required field. Review its content and layout.';
    case 'INVALID_DESTINATION':
      return 'A link or contact detail has an invalid destination. Review the source field.';
    default:
      return 'Review this item before preparing the resume for sharing.';
  }
}

export function nameFor(key: string) {
  const words = key.replace(/([a-z])([A-Z])/g, '$1 $2').replaceAll('-', ' ');
  return words.charAt(0).toUpperCase() + words.slice(1);
}

export function updateNode(
  design: DraftDesign,
  id: string,
  patch: Partial<DesignNode>,
): DraftDesign {
  return {
    ...design,
    nodes: design.nodes.map((node) => (node.id === id ? { ...node, ...patch } : node)),
  };
}

export function designRows(design: DraftDesign, root: string) {
  const nodes = new Map(design.nodes.map((node) => [node.id, node]));
  const rows: { node: DesignNode; depth: number; parent?: DesignNode }[] = [];
  const seen = new Set<string>();
  function visit(id: string, depth: number, parent?: DesignNode) {
    const node = nodes.get(id);
    if (!node || seen.has(id)) return;
    seen.add(id);
    rows.push({ node, depth, parent });
    for (const child of node.children) visit(child.node, depth + 1, node);
  }
  visit(root, 0);
  return rows;
}

export function moveDesignNode(parent: DesignNode, id: string, offset: number) {
  const position = parent.children.findIndex((child) => child.node === id);
  const neighbor = position + offset;
  if (
    position < 0 ||
    !parent.children[neighbor] ||
    parent.children[position].slot !== parent.children[neighbor].slot
  )
    return undefined;
  const children = [...parent.children];
  [children[position], children[neighbor]] = [children[neighbor], children[position]];
  return children;
}

export function placeDesignNode(design: DraftDesign, id: string, parent: DesignNode): DraftDesign {
  return {
    ...updateNode(design, parent.id, { children: [...parent.children, { node: id, slot: 5 }] }),
    unplaced: design.unplaced.filter((node) => node !== id),
  };
}
