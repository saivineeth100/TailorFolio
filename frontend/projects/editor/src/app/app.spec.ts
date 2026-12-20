import { TestBed } from '@angular/core/testing';
import { App } from './app';

it('previews and resets the sample using the shared controls', () => {
  const view = TestBed.createComponent(App);
  view.detectChanges();
  const root = view.nativeElement;
  const field = root.querySelector('input');
  const button = root.querySelector('button');
  expect(button.disabled).toBe(true);
  field.value = 'Selected projects';
  field.dispatchEvent(new Event('input'));
  view.detectChanges();
  expect(root.querySelector('h2').textContent).toBe(field.value);
  button.click();
  view.detectChanges();
  expect(field.value).toBe('Experience');
  expect(root.querySelector('h2').textContent).toBe('Experience');
});
