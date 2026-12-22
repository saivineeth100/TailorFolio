import { TestBed } from '@angular/core/testing';
import { TextField } from './text-field';

it('associates the visible label and help with a required native control', () => {
  const fixture = TestBed.createComponent(TextField);
  fixture.componentRef.setInput('name', 'secret');
  fixture.componentRef.setInput('label', 'Password');
  fixture.componentRef.setInput('type', 'password');
  fixture.componentRef.setInput('hint', 'Use a strong password');
  fixture.detectChanges();
  const root: HTMLElement = fixture.nativeElement;
  const input = root.querySelector('input')!;
  expect(input.labels?.[0].textContent).toContain('Password');
  expect(input.type).toBe('password');
  expect(input.required).toBe(true);
  expect(input.getAttribute('aria-describedby')).toBe(root.querySelector('p')?.id);
});
