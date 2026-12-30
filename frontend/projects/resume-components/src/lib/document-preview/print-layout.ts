import type { StyleMap } from './document-preview';

const paperSizes = {
  a4: { width: 210, height: 297 },
  letter: { width: 215.9, height: 279.4 },
};

export function paperFormat(page: StyleMap) {
  const paper = page['Paper'];
  const orientation = page['Orientation'];
  return {
    size: paper?.$type === 'paper' && paper.size === 1 ? 'letter' : 'a4',
    landscape: orientation?.$type === 'orientation' && orientation.orientation === 1,
  } as const;
}

/** Resolves paper dimensions and insets in millimeters from resolved page tokens. */
export function printGeometry(page: StyleMap) {
  const { size, landscape } = paperFormat(page);
  const dimensions = paperSizes[size];
  const width = landscape ? dimensions.height : dimensions.width;
  const height = landscape ? dimensions.width : dimensions.height;
  const top = inset('MarginTop', 15) + inset('HeaderReserve', 0);
  const right = inset('MarginRight', 15);
  const bottom = inset('MarginBottom', 15) + inset('FooterReserve', 0);
  const left = inset('MarginLeft', 15);
  if (left + right >= width || top + bottom >= height) {
    throw new RangeError('Leave a positive print area after margins and reserves.');
  }
  return { width, height, top, right, bottom, left };

  function inset(key: string, fallback: number) {
    const value = page[key];
    return value?.$type === 'length' &&
      value.unit === 0 &&
      Number.isFinite(value.value) &&
      value.value >= 0
      ? value.value
      : fallback;
  }
}

export const pixelsPerMillimeter = 96 / 25.4;

/** Waits for the assets requested by a laid-out paper surface. */
export async function printAssetsReady(paper: HTMLElement) {
  const document = paper.ownerDocument;
  const bounds = paper.getBoundingClientRect();
  if (!bounds.width || !bounds.height)
    throw new Error('The print surface must participate in layout.');

  // The first layout requests the fonts used by the actual text runs.
  await Promise.all([
    document.fonts.ready,
    ...Array.from(paper.querySelectorAll('img'), (image) => image.decode()),
  ]);
  if (!paper.isConnected || !paper.getClientRects().length) {
    throw new Error('The print surface was removed during measurement.');
  }
}

/** Measures laid-out fragments in CSS pixels, relative to the paper origin. */
export async function measurePrintLayout(paper: HTMLElement) {
  await printAssetsReady(paper);
  const document = paper.ownerDocument;
  const origin = paper.getBoundingClientRect();
  const range = document.createRange();
  return Array.from(paper.querySelectorAll<HTMLElement>('[data-print-fragment]'), (element) => {
    const text = [];
    const textParent = element.querySelector(':scope > [data-print-text]') ?? element;
    for (const child of textParent.childNodes) {
      if (child.nodeType !== Node.TEXT_NODE || !child.textContent?.trim()) continue;
      range.selectNodeContents(child);
      text.push(...Array.from(range.getClientRects(), relative));
    }
    return {
      handle: element.getAttribute('data-print-fragment') ?? '',
      box: relative(element.getBoundingClientRect()),
      text,
    };
  });

  function relative(rect: DOMRect) {
    return {
      x: rect.left - origin.left,
      y: rect.top - origin.top,
      width: rect.width,
      height: rect.height,
    };
  }
}
