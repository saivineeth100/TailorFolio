import { TestBed } from '@angular/core/testing';
import { Heading } from './heading';

it('renders a heading as text and preserves the semantic level', () => {
  const view = TestBed.createComponent(Heading);
  view.componentRef.setInput('text', '<i>Projects</i>');
  view.detectChanges();
  const heading = view.nativeElement.querySelector('h2');
  expect(heading.textContent).toBe('<i>Projects</i>');
  expect(heading.children.length).toBe(0);
});
