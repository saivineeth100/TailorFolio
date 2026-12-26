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

it('omits the headings and spacing of sections with no visible record content', () => {
  const view = TestBed.createComponent(ResumePage);
  view.componentRef.setInput('page', {
    name: '',
    email: '',
    sections: [],
    recordSections: [
      {
        heading: 'Contacts',
        records: [{ kind: 'Contact', version: 1, fields: { label: 'Empty' } }],
      },
      {
        heading: 'Certifications',
        records: [{ kind: 'Certification', version: 1, fields: { expiry: '' } }],
      },
      {
        heading: 'Education',
        records: [{ kind: 'Education', version: 1, fields: { credential: 'BSc Mathematics' } }],
      },
    ],
  });
  view.detectChanges();
  const root: HTMLElement = view.nativeElement;
  expect(root.querySelectorAll('section')).toHaveLength(1);
  expect(root.querySelector('h2')?.textContent).toBe('Education');
  expect(root.querySelector('h3')?.textContent).toBe('BSc Mathematics');
  expect(root.querySelector('a, img, .details')).toBeNull();
});
