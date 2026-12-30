import { NgTemplateOutlet } from '@angular/common';
import {
  afterRenderEffect,
  Component,
  computed,
  ElementRef,
  type TemplateRef,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { measurePrintLayout, paperFormat, printAssetsReady, printGeometry } from './print-layout';
import { paginatePaper, PaginationError } from './pagination';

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

export const blockPresentations = [
  'Record',
  'Timeline',
  'RuledBlock',
  'DisplayHeading',
  'WrappingRow',
  'SpacedRow',
  'Stack',
  'DateRow',
  'Tag',
] as const;

export interface DocumentElement {
  readonly handle: string;
  readonly role: (typeof semanticRoles)[number];
  readonly children: readonly DocumentElement[];
  readonly text?: string | null;
  readonly level?: number | null;
  readonly weight?: number | null;
  readonly keepWithNext?: boolean;
  readonly presentation?: (typeof blockPresentations)[number] | null;
  readonly variant?: string | null;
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

const scriptFallbacks = '"Noto Sans Devanagari Variable", "Noto Sans Telugu Variable"';
const webScriptFaces = '"TailorFolio Devanagari", "TailorFolio Telugu", ';

function font(value: StyleValue | undefined, paper: boolean) {
  if (paper) {
    const serif = value?.$type === 'font' && value.face.version === 1 && value.face.id === 'serif';
    return serif
      ? '"Noto Serif Variable", ' + scriptFallbacks + ', "Noto Sans Variable"'
      : '"Noto Sans Variable", ' + scriptFallbacks;
  }
  if (value?.$type !== 'font' || value.face.version !== 1) return null;
  return value.face.id === 'serif'
    ? webScriptFaces + 'Georgia, serif'
    : value.face.id === 'sans'
      ? webScriptFaces + 'system-ui, sans-serif'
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
  host: {
    '[attr.data-print-page]': 'printPage()',
    '[class.paper-layout]': 'paperLayout()',
    '[class.fit-paper]': 'fitPaper()',
  },
  templateUrl: './document-preview.html',
  styleUrl: './document-preview.scss',
})
export class DocumentPreview {
  readonly document = input.required<ResumeDocument>();
  readonly paperLayout = input(false);
  readonly paginate = input(false);
  readonly fallbackToPaper = input(false);
  readonly fitPaper = input(false);
  readonly onePageGoal = input(false);
  /** Offer browser printing only on a dedicated resume surface, never on a miniature or worker. */
  readonly printable = input(false);
  protected readonly printPage = computed(() => {
    if (!this.printable() || !this.paperLayout()) return null;
    const { size, landscape } = paperFormat(this.document().page);
    return landscape ? size + '-landscape' : size;
  });

  protected print() {
    if (this.printPage() && this.measuredPages()) window.print();
  }

  /** Optional editor affordances keyed by opaque document fragment handles. */
  readonly inspectionLabels = input<ReadonlyMap<string, string>>(new Map());
  readonly textEditor = input<TemplateRef<unknown>>();
  readonly editingHandle = input('');
  readonly editRequested = output<string>();
  readonly dropHandles = input<ReadonlySet<string>>(new Set());
  readonly componentDropped = output<string>();
  /** Optional editor tools for a section or article. Never projected on paper. */
  readonly blockTools = input<TemplateRef<{ $implicit: string }>>();
  readonly highlighted = input<ReadonlySet<string>>(new Set());
  readonly inspected = output<string>();
  private readonly paper = viewChild<ElementRef<HTMLElement>>('paper');
  private readonly pages = viewChild<ElementRef<HTMLElement>>('pages');
  protected readonly pagePlan = signal<ReturnType<typeof paginatePaper> | null>(null);
  readonly measuredPages = computed(() => this.pagePlan()?.pages ?? 0);
  protected readonly pageError = signal<{ code: string; handle?: string } | null>(null);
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
  protected readonly paperStyle = computed(() => {
    const { width, height, top, right, bottom, left } = printGeometry(this.document().page);
    return {
      width: `${width}mm`,
      '--paper-width': `${width}mm`,
      minHeight: `${height}mm`,
      padding: `${top}mm ${right}mm ${bottom}mm ${left}mm`,
    };
  });

  constructor() {
    afterRenderEffect((onCleanup) => {
      const source = this.paper()?.nativeElement;
      const pages = this.pages()?.nativeElement;
      const document = this.document();
      if (!source || !pages) return;
      pages.classList.remove('fitted');
      pages.replaceChildren();
      this.pagePlan.set(null);
      this.pageError.set(null);
      let cancelled = false;
      onCleanup(() => {
        cancelled = true;
      });
      void printAssetsReady(source)
        .then(() => {
          if (cancelled || this.document() !== document) return;
          this.pagePlan.set(
            paginatePaper(document.root, source, pages, printGeometry(document.page)),
          );
          pages.classList.add('fitted');
        })
        .catch((error: unknown) => {
          if (cancelled || this.document() !== document) return;
          pages.replaceChildren();
          this.pageError.set(
            error instanceof PaginationError
              ? { code: error.code, handle: error.handle }
              : { code: 'PRINT_LAYOUT_UNAVAILABLE' },
          );
        });
    });
  }

  protected canInspect(handle: string) {
    return !this.paperLayout() && this.inspectionLabels().has(handle);
  }

  /** Reads one measured snapshot from the current, laid-out paper preview. */
  async measure() {
    const document = this.document();
    const paper = this.paper()?.nativeElement;
    if (!paper) throw new Error('Open the paper layout before measuring it.');
    const fragments = await measurePrintLayout(paper);
    if (document !== this.document() || paper !== this.paper()?.nativeElement) {
      throw new Error('The print preview changed during measurement.');
    }
    return { geometry: printGeometry(document.page), fragments };
  }

  protected styles(node: DocumentElement) {
    const values = node.style;
    const heading = node.role === 'Heading';
    const marker = values['BulletMarker'];
    const ink = heading ? 'HeadingColor' : node.role === 'Link' ? 'LinkColor' : 'BodyColor';
    const fontSize = length(values[heading ? 'HeadingSize' : 'BodySize']);
    const inset = length(values['BlockInset']);
    const tag = node.presentation === 'Tag';
    const gap = length(
      values[
        node.role === 'Columns' ? 'ColumnGap' : node.role === 'Section' ? 'SectionGap' : 'ItemGap'
      ],
    );
    const underline = values['LinkDecoration'];
    return {
      color: color(values[ink]),
      backgroundColor: node.role === 'Page' ? color(values['Surface']) : null,
      fontFamily: font(values[heading ? 'HeadingFont' : 'BodyFont'], this.paperLayout()),
      fontSize,
      fontWeight: number(values[heading ? 'HeadingWeight' : 'BodyWeight']),
      lineHeight: number(values['LineHeight']),
      gap,
      '--block-accent': node.presentation ? color(values['RuleColor']) : null,
      '--block-rule': node.presentation ? length(values['RuleWidth']) : null,
      borderRadius: node.role === 'Article' && !tag ? length(values['BorderRadius']) : null,
      padding:
        node.role === 'Page' && !this.paperLayout()
          ? this.margins()
          : node.role === 'Article' && !tag && node.presentation !== 'Timeline'
            ? inset
            : null,
      '--block-inset': node.presentation === 'Timeline' ? inset : null,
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
