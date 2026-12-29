import type { DocumentElement } from './document-preview';
import { pixelsPerMillimeter, printGeometry } from './print-layout';

type Path = readonly DocumentElement[];
type TextRange = { readonly start: number; readonly end: number };
type Piece = { readonly node: DocumentElement; readonly path: Path; readonly range?: TextRange };
type Block = { readonly piece: Piece; readonly before: readonly Piece[] };

interface Flow {
  path(): Path;
  advance(): boolean;
  introduction?(): readonly Piece[];
  placed?(): void;
}

export class PaginationError extends Error {
  constructor(
    readonly handle: string,
    readonly code: 'NO_LEGAL_BREAK' | 'PAGINATION_LIMIT' = 'NO_LEGAL_BREAK',
  ) {
    super(code);
  }
}

const maxPages = 100;
const maxRegionAttempts = 12;
const subpixel = 0.05;

/** Plans and mounts explicit pages using the same laid-out, resource-ready resume markup. */
export function paginatePaper(
  root: DocumentElement,
  source: HTMLElement,
  target: HTMLElement,
  geometry: ReturnType<typeof printGeometry>,
) {
  const height = geometry.height * pixelsPerMillimeter;
  const naturalHeight = source.getBoundingClientRect().height;
  const pagination = new Pagination(source, target, height);
  const flow = { path: () => [], advance: () => pagination.newPage() };
  if (
    root.role === 'Document' &&
    root.children.length > 1 &&
    root.children.every((node) => node.role === 'Page')
  ) {
    for (const page of root.children) {
      const blocks = flowBlocks([page], [root]);
      if (!blocks.length) continue;
      pagination.newPage();
      pagination.fill(blocks, flow);
    }
  } else {
    pagination.fill(flowBlocks([root]), flow);
  }
  if (!pagination.pageHasContent) target.lastElementChild?.remove();
  return {
    pages: target.children.length,
    relaxedLineBreak: pagination.relaxedLineBreak,
    // Only the same-width, single-column flow supplies a useful reduction estimate.
    reductionMm: source.querySelector('.columns')
      ? null
      : Math.ceil((Math.max(0, naturalHeight - height) / pixelsPerMillimeter) * 10) / 10,
  };
}

function flowBlocks(nodes: Path, path: Path = [], metadata = false): Block[] {
  const blocks: Block[] = [];
  let before: Piece[] = [];
  for (const node of nodes) {
    const piece = { node, path };
    if (
      node.role === 'Space' ||
      node.role === 'Heading' ||
      node.keepWithNext ||
      (metadata && !blocks.length && leadingDetail(node))
    ) {
      before.push(piece);
      continue;
    }
    if (
      node.children.length &&
      !node.text &&
      ['Document', 'Page', 'Section', 'Group'].includes(node.role) &&
      !leadingDetail(node)
    ) {
      const children = flowBlocks(node.children, [...path, node]);
      if (children.length) {
        const [first, ...rest] = children;
        blocks.push({ ...first, before: [...before, ...first.before] }, ...rest);
        before = [];
      }
      continue;
    }
    if (!node.text?.trim() && !node.children.length) continue;
    blocks.push({ piece, before });
    before = [];
  }
  // A title-only page is meaningful. Trailing decoration cannot create a page.
  const remaining = before.filter(({ node }) => node.role !== 'Space');
  const last = remaining.pop();
  if (last) blocks.push({ piece: last, before: remaining });
  return blocks;
}

function leadingDetail(node: DocumentElement): boolean {
  return (
    ['Date', 'Label', 'Detail', 'Link'].includes(node.role) ||
    (node.role === 'Group' && node.children.length > 0 && node.children.every(leadingDetail))
  );
}

class Pagination {
  private readonly nodes: ReadonlyMap<string, HTMLElement>;
  private page: HTMLElement;
  pageHasContent = false;
  relaxedLineBreak = false;

  constructor(
    private readonly source: HTMLElement,
    private readonly target: HTMLElement,
    private readonly height: number,
  ) {
    this.nodes = new Map(
      Array.from(source.querySelectorAll<HTMLElement>('[data-print-fragment]'), (element) => [
        element.getAttribute('data-print-fragment') ?? '',
        element,
      ]),
    );
    this.target.replaceChildren();
    this.page = this.emptyPage();
  }

  newPage() {
    if (!this.pageHasContent) return false;
    if (this.target.children.length >= maxPages) throw new PaginationError('', 'PAGINATION_LIMIT');
    this.page = this.emptyPage();
    this.pageHasContent = false;
    return true;
  }

  private emptyPage() {
    const page = this.source.cloneNode(false) as HTMLElement;
    page.classList.remove('pagination-source');
    page.removeAttribute('aria-hidden');
    page.removeAttribute('inert');
    page.setAttribute('data-print-surface', '');
    this.target.append(page);
    return page;
  }

  fill(initial: readonly Block[], flow: Flow) {
    const pending = [...initial].reverse();
    while (pending.length) {
      let block = pending.pop()!;
      for (let attempts = 0; ; attempts++) {
        const { piece, before } = block;
        if (attempts >= maxRegionAttempts)
          throw new PaginationError(piece.node.handle, 'PAGINATION_LIMIT');
        if (this.tryPlace(block, flow)) break;
        // Columns are flows. Use the space below the introduction even if the whole
        // group would fit on a fresh page. Individual records still stay together.
        if (piece.node.role === 'Columns') {
          this.columns(block, flow);
          break;
        }
        const fitsFresh = this.fitsFresh(block, flow);
        if (
          !fitsFresh &&
          ['Article', 'List'].includes(piece.node.role) &&
          piece.node.children.length
        ) {
          const [first, ...rest] = flowBlocks(
            piece.node.children,
            [...piece.path, piece.node],
            true,
          );
          if (!first) throw new PaginationError(piece.node.handle);
          pending.push(...rest.reverse());
          block = { ...first, before: [...before, ...first.before] };
          continue;
        }
        if (!fitsFresh && this.splittable(piece)) {
          // A complete remainder that fits elsewhere still moves as a unit. Only an
          // oversized text block is eligible for a split inside a paragraph or bullet.
          const end = this.placeTextPrefix(block, flow);
          if (end !== null) {
            pending.push({
              piece: {
                ...piece,
                range: { start: end, end: piece.range?.end ?? piece.node.text!.length },
              },
              before: [],
            });
            flow.advance();
            break;
          }
        }
        if (!flow.advance()) throw new PaginationError(piece.node.handle);
      }
    }
  }

  private columns(block: Block, parent: Flow) {
    const { piece, before } = block;
    const tracks = piece.node.children;
    let introduced = false;
    let track = 0;
    const flow: Flow = {
      path: () => [...parent.path(), ...piece.path, piece.node, tracks[track]],
      advance: () => {
        if (track + 1 < tracks.length) {
          track++;
          return true;
        }
        track = 0;
        return parent.advance();
      },
      introduction: () =>
        introduced
          ? []
          : [...(parent.introduction?.() ?? []), ...this.withPath(before, parent.path())],
      placed: () => {
        introduced = true;
        parent.placed?.();
      },
    };
    if (tracks.some((node) => node.role === 'Sidebar')) {
      // Finish each independent region before opening the next, including on later pages.
      flow.advance = () => parent.advance();
      for (; track < tracks.length; track++) this.fill(flowBlocks(tracks[track].children), flow);
    } else {
      this.fill(
        tracks.flatMap((column) => flowBlocks(column.children)),
        flow,
      );
    }
  }

  private fitsFresh(block: Block, flow: Flow) {
    if (!this.pageHasContent) return false;
    const empty = this.emptyPage();
    try {
      this.appendBlock(empty, block, flow);
      return this.fits(empty);
    } finally {
      empty.remove();
    }
  }

  private tryPlace(block: Block, flow: Flow) {
    const { undo } = this.appendBlock(this.page, block, flow);
    if (!this.fits(this.page)) {
      undo();
      return false;
    }
    this.pageHasContent = true;
    flow.placed?.();
    return true;
  }

  private fits(page: HTMLElement) {
    const bounds = page.getBoundingClientRect();
    return bounds.height <= this.height + subpixel && page.scrollWidth <= Math.ceil(bounds.width);
  }

  private withPath(pieces: readonly Piece[], prefix: Path): Piece[] {
    return pieces.map((piece) => ({ ...piece, path: [...prefix, ...piece.path] }));
  }

  private appendBlock(page: HTMLElement, { before, piece }: Block, flow: Flow) {
    const path = flow.path();
    const added: HTMLElement[] = [];
    const pieces = [
      ...(flow.introduction?.() ?? []),
      ...this.withPath(before, path),
      ...this.withPath([piece], path),
    ];
    let element: HTMLElement = page;
    for (const content of pieces) {
      let parent = page;
      for (const frame of content.path) {
        const existing = Array.from(parent.children).find(
          (child) => child.getAttribute('data-print-fragment') === frame.handle,
        );
        parent = (existing as HTMLElement | undefined) ?? this.append(parent, frame, added, false);
      }
      if (content.node.role === 'Space' && !parent.childElementCount) continue;
      element = this.append(parent, content.node, added, true);
      if (content.range) this.sliceText(element, content.node, content.range);
    }
    return { element, undo: () => added.reverse().forEach((node) => node.remove()) };
  }

  private append(parent: HTMLElement, node: DocumentElement, added: HTMLElement[], deep: boolean) {
    const source = this.nodes.get(node.handle);
    if (!source) throw new PaginationError(node.handle);
    const element = source.cloneNode(deep) as HTMLElement;
    if (!deep && node.role === 'Columns') {
      // Empty tracks retain their original weight and do not contain any text.
      for (const child of node.children) this.append(element, child, added, false);
    }
    parent.append(element);
    added.push(element);
    return element;
  }

  private splittable({ node }: Piece) {
    return (
      (node.role === 'Text' || node.role === 'ListItem') && !!node.text && !node.children.length
    );
  }

  private sliceText(element: HTMLElement, node: DocumentElement, { start, end }: TextRange) {
    element.textContent = node.text!.slice(start, end);
    element.setAttribute('data-print-start', String(start));
    element.setAttribute('data-print-end', String(end));
    if (start && node.role === 'ListItem') element.style.listStyleType = 'none';
  }

  private placeTextPrefix(block: Block, flow: Flow) {
    const { piece } = block;
    const start = piece.range?.start ?? 0;
    const probe = this.appendBlock(this.page, block, flow);
    const breaks = wrappedLineStarts(probe.element).map((offset) => start + offset);
    probe.undo();
    const prefix = (end: number) => ({ ...block, piece: { ...piece, range: { start, end } } });
    // Search measured line boundaries, preserving two lines on either side where possible.
    let low = this.pageHasContent ? 1 : 0;
    let high = this.pageHasContent ? breaks.length - 2 : breaks.length - 1;
    let best = -1;
    while (low <= high) {
      const middle = Math.floor((low + high) / 2);
      const { undo } = this.appendBlock(this.page, prefix(breaks[middle]), flow);
      const fits = this.fits(this.page);
      undo();
      if (fits) {
        best = middle;
        low = middle + 1;
      } else {
        high = middle - 1;
      }
    }
    if (best < 0) return null;
    if (best === breaks.length - 1 && best >= 2) best--;
    const end = breaks[best];
    if (!this.tryPlace(prefix(end), flow)) throw new PaginationError(piece.node.handle);
    this.relaxedLineBreak ||= best === 0 || best === breaks.length - 1;
    return end;
  }
}

function wrappedLineStarts(element: HTMLElement) {
  const text = Array.from(element.childNodes).find((node) => node.nodeType === Node.TEXT_NODE);
  const contents = text?.textContent;
  if (!text || !contents) return [];
  const range = element.ownerDocument.createRange();
  const lineHeight = Number.parseFloat(getComputedStyle(element).lineHeight);
  const tolerance = Number.isFinite(lineHeight) ? lineHeight / 2 : 5;
  const breaks: number[] = [];
  let previousLineCenter: number | undefined;
  const graphemes = new Intl.Segmenter(undefined, { granularity: 'grapheme' });
  for (const { index, segment } of graphemes.segment(contents)) {
    range.setStart(text, index);
    range.setEnd(text, index + segment.length);
    const box = range.getBoundingClientRect();
    if (!box.width) continue;
    const center = box.top + box.height / 2;
    if (previousLineCenter === undefined || center - previousLineCenter > tolerance) {
      if (previousLineCenter !== undefined) breaks.push(index);
      previousLineCenter = center;
    }
  }
  return breaks;
}
