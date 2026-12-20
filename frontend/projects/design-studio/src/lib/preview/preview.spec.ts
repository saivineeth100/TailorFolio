import { TestBed } from '@angular/core/testing';
import { Preview } from './preview';

it('emits edits without mutating the supplied heading', () => {
  const view = TestBed.createComponent(Preview);
  view.componentRef.setInput('title', 'Experience');
  const changed = vi.fn();
  view.componentInstance.titleChange.subscribe(changed);
  view.detectChanges();
  const field = view.nativeElement.querySelector('input');
  expect(field.labels[0].textContent).toBe('Section heading');
  field.value = 'Projects';
  field.dispatchEvent(new Event('input'));
  expect(changed).toHaveBeenCalledWith('Projects');
  expect(view.componentInstance.title()).toBe('Experience');
});
