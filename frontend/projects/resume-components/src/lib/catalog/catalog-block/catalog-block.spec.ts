import { TestBed } from '@angular/core/testing';
import { CatalogBlock, type ResolvedCatalogBlock } from './catalog-block';

function render(block: ResolvedCatalogBlock): HTMLElement {
  const fixture = TestBed.createComponent(CatalogBlock);
  fixture.componentRef.setInput('block', block);
  fixture.detectChanges();
  return fixture.nativeElement;
}

it('renders headings and body as semantic text and escapes applicant markup', () => {
  const heading = render({ id: 'heading', version: 1, text: 'Projects' });
  expect(heading.querySelector('h2')?.textContent).toBe('Projects');
  const body = render({
    id: 'text',
    version: 1,
    text: '<img> \u0c24\u0c46\u0c32\u0c41\u0c17\u0c41',
  });
  expect(body.querySelector('p')?.textContent).toContain('<img>');
  expect(body.querySelector('img')).toBeNull();
});

it('keeps spacers decorative and date precision intact', () => {
  const spacer = render({ id: 'spacer', version: 1 });
  expect(spacer.querySelector('.spacer')?.getAttribute('aria-hidden')).toBe('true');
  const range = render({ id: 'date-range', version: 1, start: '2024', end: '2025-03' });
  expect(Array.from(range.querySelectorAll('time'), (time) => time.dateTime)).toEqual([
    '2024',
    '2025-03',
  ]);
  expect(range.textContent).toContain('-');
  const openRange = render({ id: 'date-range', version: 1, start: '2024' });
  expect(openRange.textContent?.trim()).toBe('2024');
});

it('omits the contact separator when the label is missing and drops blank bullets', () => {
  const contact = render({ id: 'contact-item', version: 1, value: 'mira@example.invalid' });
  expect(contact.textContent?.trim()).toBe('mira@example.invalid');
  const list = render({ id: 'bullet-list', version: 1, items: ['First', '  ', 'First', 'Third'] });
  expect(Array.from(list.querySelectorAll('li'), (bullet) => bullet.textContent)).toEqual([
    'First',
    'First',
    'Third',
  ]);
});

it('uses the approved web destination and keeps the caption plain text', () => {
  const link = render({
    id: 'link',
    version: 1,
    destination: 'https://example.invalid/demo',
    label: '<Demo>',
  }).querySelector('a');
  expect(link?.getAttribute('href')).toBe('https://example.invalid/demo');
  expect(link?.textContent).toBe('<Demo>');
});

it.each(['javascript:alert(1)', '//example.invalid', 'https://user@example.invalid', 'https://'])(
  'does not render an anchor for %s',
  (destination) => {
    expect(render({ id: 'link', version: 1, destination }).querySelector('a')).toBeNull();
  },
);

it.each<ResolvedCatalogBlock>([
  { id: 'heading', version: 2, text: 'Future heading' },
  { id: 'heading', version: 1, text: ' ' },
  { id: 'text', version: 1, text: '' },
  { id: 'date-range', version: 1 },
  { id: 'contact-item', version: 1, label: 'Contact', value: ' ' },
  { id: 'bullet-list', version: 1, items: [' '] },
])('collapses unsupported versions and empty content', (block) => {
  expect(render(block).childElementCount).toBe(0);
});
