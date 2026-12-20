import { TestBed } from '@angular/core/testing';
import { Action } from './action';

it('emits only enabled activations and never submits a form', () => {
  const view = TestBed.createComponent(Action);
  const clicked = vi.fn();
  view.componentInstance.activated.subscribe(clicked);
  view.detectChanges();
  const button = view.nativeElement.querySelector('button');
  expect(button.type).toBe('button');
  button.click();
  view.componentRef.setInput('disabled', true);
  view.detectChanges();
  button.click();
  expect(clicked).toHaveBeenCalledTimes(1);
});
