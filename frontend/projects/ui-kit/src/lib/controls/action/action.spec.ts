import { TestBed } from '@angular/core/testing';
import { Action } from './action';

it('uses a non-submit button and emits only when enabled', () => {
  const view = TestBed.createComponent(Action);
  const clicked = vi.fn();
  view.componentInstance.activated.subscribe(clicked);
  view.detectChanges();
  const button = view.nativeElement.querySelector('button');
  expect(button.type).toBe('button');
  button.click();
  expect(clicked).toHaveBeenCalledTimes(1);
  view.componentRef.setInput('disabled', true);
  view.detectChanges();
  expect(button.disabled).toBe(true);
  button.click();
  expect(clicked).toHaveBeenCalledTimes(1);
});
