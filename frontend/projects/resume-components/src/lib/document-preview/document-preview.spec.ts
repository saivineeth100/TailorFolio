import { TestBed } from '@angular/core/testing';
import { DocumentPreview, type ResumeDocument } from './document-preview';
import { printGeometry } from './print-layout';

it('swaps the paper dimensions without rounding fractional margins and reserves', () => {
  const mm = (value: number) => ({ $type: 'length' as const, value, unit: 0 });
  expect(
    printGeometry({
      Paper: { $type: 'paper', size: 1 },
      Orientation: { $type: 'orientation', orientation: 1 },
      MarginTop: mm(14.25),
      MarginRight: mm(17.75),
      MarginBottom: mm(16),
      MarginLeft: mm(18.125),
      HeaderReserve: mm(6.5),
      FooterReserve: mm(7.25),
    }),
  ).toEqual({ width: 279.4, height: 215.9, top: 20.75, right: 17.75, bottom: 23.25, left: 18.125 });
  expect(() => printGeometry({ MarginLeft: mm(209), MarginRight: mm(1) })).toThrow(RangeError);
});

it('assigns a named print page only to a dedicated printable preview', () => {
  const fixture = TestBed.createComponent(DocumentPreview);
  const host = fixture.nativeElement as HTMLElement;
  const document: ResumeDocument = {
    root: { handle: 'root', role: 'Document', style: {}, children: [] },
    page: {},
    destinations: [],
  };
  fixture.componentRef.setInput('document', document);
  fixture.componentRef.setInput('paperLayout', true);
  fixture.detectChanges();
  expect(host.hasAttribute('data-print-page')).toBe(false);
  fixture.componentRef.setInput('printable', true);
  fixture.detectChanges();
  expect(host.getAttribute('data-print-page')).toBe('a4');
  fixture.componentRef.setInput('document', {
    ...document,
    page: {
      Paper: { $type: 'paper', size: 1 },
      Orientation: { $type: 'orientation', orientation: 1 },
    },
  });
  fixture.detectChanges();
  expect(host.getAttribute('data-print-page')).toBe('letter-landscape');
  fixture.componentRef.setInput('paperLayout', false);
  fixture.detectChanges();
  expect(host.hasAttribute('data-print-page')).toBe(false);
});

it('renders ordered fragments as text and permits only supported link destinations', () => {
  const fixture = TestBed.createComponent(DocumentPreview);
  const document: ResumeDocument = {
    root: {
      handle: 'root',
      role: 'Document',
      style: {},
      children: [
        {
          handle: 'title',
          role: 'Heading',
          level: 2,
          text: '<b>Literal heading</b>',
          style: {},
          children: [],
        },
        { handle: 'project', role: 'Text', text: 'First content', style: {}, children: [] },
        {
          handle: 'unsafe',
          role: 'Link',
          link: 'unsafe',
          text: 'Unsafe label',
          style: {},
          children: [],
        },
        { handle: 'safe', role: 'Link', link: 'safe', text: 'Safe label', style: {}, children: [] },
      ],
    },
    page: {},
    destinations: [
      { handle: 'unsafe', destination: 'javascript:void(0)' },
      { handle: 'safe', destination: 'https://example.test/project' },
    ],
  };
  fixture.componentRef.setInput('document', document);
  fixture.detectChanges();
  const root: HTMLElement = fixture.nativeElement;
  expect(root.querySelector('[role=heading]')?.textContent?.trim()).toBe('<b>Literal heading</b>');
  expect(root.querySelector('b')).toBeNull();
  expect(root.querySelectorAll('a')).toHaveLength(1);
  expect(root.querySelector('a')?.getAttribute('href')).toBe('https://example.test/project');
  expect(root.textContent?.indexOf('First content')).toBeLessThan(
    root.textContent?.indexOf('Safe label') ?? 0,
  );

  const handles: string[] = [];
  fixture.componentInstance.inspected.subscribe((handle) => handles.push(handle));
  fixture.componentRef.setInput('inspectionLabels', new Map([['safe', 'Project links']]));
  fixture.detectChanges();
  const inspect = root.querySelector('button');
  expect(inspect?.getAttribute('aria-label')).toBe('Safe label / Inspect Project links');
  expect(root.querySelector('a')).toBeNull();
  inspect?.click();
  expect(handles).toEqual(['safe']);
});
