import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, input, output } from '@angular/core';

export type StyleValue =
  | { readonly $type: 'color'; readonly hex: string }
  | { readonly $type: 'font'; readonly face: { readonly id: string; readonly version: number } }
  | { readonly $type: 'length'; readonly value: number; readonly unit: number }
  | { readonly $type: 'number'; readonly value: number }
  | { readonly $type: 'paper'; readonly size: number }
  | { readonly $type: 'orientation'; readonly orientation: number }
  | { readonly $type: 'bullet'; readonly marker: number }
  | { readonly $type: 'underline'; readonly enabled: boolean }
  | { readonly $type: 'reference'; readonly token: number };

export type StyleMap = Readonly<Partial<Record<string, StyleValue>>>;

export const semanticRoles = [
  'Document',
  'Page',
  'Header',
  'Footer',
  'Group',
  'Section',
  'Columns',
  'Column',
  'Sidebar',
  'Article',
  'Heading',
  'Text',
  'Detail',
  'Label',
  'List',
  'ListItem',
  'Date',
  'Link',
  'Space',
] as const;

export interface DocumentElement {
  readonly handle: string;
  readonly role: (typeof semanticRoles)[number];
  readonly children: readonly DocumentElement[];
  readonly text?: string | null;
  readonly level?: number | null;
  readonly weight?: number | null;
  readonly link?: string | null;
  readonly style: StyleMap;
}

export interface ResumeDocument {
  readonly root: DocumentElement;
  readonly page: StyleMap;
  readonly destinations: readonly { handle: string; destination: string }[];
}

function color(value: StyleValue | undefined) {
  return value?.$type === 'color' && /^#[0-9a-f]{6}$/i.test(value.hex) ? value.hex : null;
}

function length(value: StyleValue | undefined) {
  if (
    value?.$type !== 'length' ||
    !Number.isFinite(value.value) ||
    value.value < 0 ||
    value.value > 297
  )
    return null;
  const unit = ['mm', 'pt', 'em'][value.unit];
  return unit ? String(value.value) + unit : null;
}

function number(value: StyleValue | undefined) {
  return value?.$type === 'number' && Number.isFinite(value.value) ? value.value : null;
}

function font(value: StyleValue | undefined) {
  if (value?.$type !== 'font' || value.face.version !== 1) return null;
  return value.face.id === 'serif'
    ? 'Georgia, serif'
    : value.face.id === 'sans'
      ? 'system-ui, sans-serif'
      : null;
}

function destination(value: string) {
  try {
    const url = new URL(value);
    return ['https:', 'http:', 'mailto:', 'tel:'].includes(url.protocol) &&
      !url.username &&
      !url.password
      ? value
      : null;
  } catch {
    return null;
  }
}

@Component({
  selector: 'tf-document-preview',
  imports: [NgTemplateOutlet],
  templateUrl: './document-preview.html',
  styleUrl: './document-preview.scss',
})
export class DocumentPreview {
  readonly document = input.required<ResumeDocument>();
  /** Optional editor affordances keyed by opaque document fragment handles. */
  readonly inspectionLabels = input<ReadonlyMap<string, string>>(new Map());
  readonly inspected = output<string>();
  protected readonly destinations = computed(
    () =>
      new Map(
        this.document().destinations.map(({ handle, destination: value }) => [
          handle,
          destination(value),
        ]),
      ),
  );
  protected readonly margins = computed(() => {
    const page = this.document().page;
    return ['MarginTop', 'MarginRight', 'MarginBottom', 'MarginLeft']
      .map((key) => length(page[key]) ?? '0')
      .join(' ');
  });

  protected styles(node: DocumentElement) {
    const values = node.style;
    const heading = node.role === 'Heading';
    const marker = values['BulletMarker'];
    const underline = values['LinkDecoration'];
    return {
      color: color(
        values[heading ? 'HeadingColor' : node.role === 'Link' ? 'LinkColor' : 'BodyColor'],
      ),
      backgroundColor: node.role === 'Page' ? color(values['Surface']) : null,
      fontFamily: font(values[heading ? 'HeadingFont' : 'BodyFont']),
      fontSize: length(values[heading ? 'HeadingSize' : 'BodySize']),
      fontWeight: number(values[heading ? 'HeadingWeight' : 'BodyWeight']),
      lineHeight: number(values['LineHeight']),
      gap: length(
        values[
          node.role === 'Columns' ? 'ColumnGap' : node.role === 'Section' ? 'SectionGap' : 'ItemGap'
        ],
      ),
      borderRadius: node.role === 'Article' ? length(values['BorderRadius']) : null,
      padding:
        node.role === 'Page'
          ? this.margins()
          : node.role === 'Article'
            ? length(values['BlockInset'])
            : null,
      gridTemplateColumns:
        node.role === 'Columns'
          ? node.children
              .map((child) => 'minmax(0, ' + Math.max(1, Math.min(12, child.weight ?? 1)) + 'fr)')
              .join(' ')
          : null,
      listStyleType:
        node.role === 'List' && marker?.$type === 'bullet'
          ? ['disc', 'circle', 'square'][marker.marker]
          : null,
      textDecoration:
        node.role === 'Link' && underline?.$type === 'underline'
          ? underline.enabled
            ? 'underline'
            : 'none'
          : null,
      borderColor: node.role === 'Space' ? color(values['RuleColor']) : null,
      borderTopWidth: node.role === 'Space' ? length(values['RuleWidth']) : null,
    };
  }
}
