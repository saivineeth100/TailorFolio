import { TestBed } from '@angular/core/testing';
import { ResumePage } from './resume-page';

it('renders only populated sections in order and treats markup as text', () => {
  const markupWithTelugu = '<img> \u0c24\u0c46\u0c32\u0c41\u0c17\u0c41';
  const view = TestBed.createComponent(ResumePage);
  view.componentRef.setInput('page', {
    name: 'Mira',
    email: '',
    sections: [
      { heading: 'Empty', text: ' ' },
      { heading: 'Projects', text: markupWithTelugu },
      { heading: 'Education', text: 'Degree' },
    ],
  });
  view.detectChanges();
  const root: HTMLElement = view.nativeElement;
  expect(Array.from(root.querySelectorAll('h2'), (h) => h.textContent)).toEqual([
    'Projects',
    'Education',
  ]);
  expect(root.textContent).toContain(markupWithTelugu);
  expect(root.querySelector('img')).toBeNull();
});
