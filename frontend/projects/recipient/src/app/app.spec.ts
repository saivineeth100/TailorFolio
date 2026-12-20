import { TestBed } from '@angular/core/testing';
import { App } from './app';

it('renders the shared heading without owner controls', () => {
  const view = TestBed.createComponent(App);
  view.detectChanges();
  expect(view.nativeElement.querySelector('tf-heading h2').textContent).toBe('Experience');
  expect(view.nativeElement.querySelector('input,button')).toBeNull();
});
