const approved = new Set(['Noto Sans', 'Noto Serif', 'Noto Sans Devanagari', 'Noto Sans Telugu']);

/** Inspects shaped text in the pinned Chromium browser. Inspect only after measurement. */
export async function printFontFindings(page, fragments) {
  const session = await page.context().newCDPSession(page);
  try {
    await session.send('DOM.enable');
    await session.send('CSS.enable');
    const { root } = await session.send('DOM.getDocument');
    const inspected = await page.locator('[data-print-fragment]').evaluateAll((elements) =>
      elements.map((element) => ({
        handle: element.getAttribute('data-print-fragment'),
        selector:
          '[data-print-fragment="' + CSS.escape(element.getAttribute('data-print-fragment')) + '"]',
        primary: getComputedStyle(element)
          .fontFamily.split(',')[0]
          .replaceAll('"', '')
          .replace(/ Variable$/, ''),
        directText: !!element.querySelector(':scope > [data-print-text]'),
      })),
    );
    const byHandle = new Map(inspected.map((entry) => [entry.handle, entry]));
    const findings = [];
    for (const { handle, text } of fragments) {
      if (!text.length) continue;
      const { selector, primary, directText } = byHandle.get(handle);
      const { nodeId } = await session.send('DOM.querySelector', {
        nodeId: root.nodeId,
        selector: directText ? selector + ' > [data-print-text]' : selector,
      });
      const { fonts } = await session.send('CSS.getPlatformFontsForNode', { nodeId });
      if (
        !fonts.length ||
        fonts.some((face) => !face.isCustomFont || !approved.has(face.familyName))
      ) {
        findings.push({ code: 'TEXT_UNRENDERABLE', handle });
      } else {
        const fallbacks = fonts
          .map((face) => face.familyName)
          .filter((family) => family !== primary);
        if (fallbacks.length) findings.push({ code: 'FONT_SUBSTITUTION', handle, fallbacks });
      }
    }
    return findings;
  } finally {
    await session.detach();
  }
}
