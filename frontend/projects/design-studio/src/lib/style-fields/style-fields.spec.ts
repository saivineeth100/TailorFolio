import { TestBed } from '@angular/core/testing';
import type { StyleMap } from 'resume-components';
import { StyleFields } from './style-fields';

it('removes only the local declaration when resetting an inherited token', () => {
  const fixture = TestBed.createComponent(StyleFields);
  const accent = { $type: 'color', hex: '#142D64' } as const;
  fixture.componentRef.setInput('tokens', {
    Accent: accent,
    HeadingColor: { $type: 'color', hex: '#412D52' },
  });
  const changes: StyleMap[] = [];
  fixture.componentInstance.valuesChange.subscribe((value) => changes.push(value));
  fixture.detectChanges();
  const root: HTMLElement = fixture.nativeElement;
  root.querySelector<HTMLButtonElement>('[aria-label="Reset Heading Color to inherited"]')?.click();
  expect(changes).toEqual([{ Accent: accent }]);
  expect(root.textContent).not.toContain('Margin Top');
});

it('selects the saved body font when the font options first render', () => {
  const fixture = TestBed.createComponent(StyleFields);
  const face = { id: 'serif', version: 1 };
  fixture.componentRef.setInput('tokens', { BodyFont: { $type: 'font', face } });
  fixture.componentRef.setInput('fonts', [{ id: 'sans', version: 1 }, face]);
  fixture.detectChanges();
  const root: HTMLElement = fixture.nativeElement;
  expect(root.querySelector<HTMLSelectElement>('select[id$="BodyFont"]')?.value).toBe('serif');
});
