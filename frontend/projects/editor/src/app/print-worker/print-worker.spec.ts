import { TestBed } from '@angular/core/testing';
import { APPROVED_DOCUMENT, PrintWorker } from './print-worker';

it('gives the isolated root only the supplied document and enables measured printing', () => {
  const document = {
    root: { handle: 'root', role: 'Document', style: {}, children: [] },
    page: {},
    destinations: [],
  };
  TestBed.configureTestingModule({
    providers: [{ provide: APPROVED_DOCUMENT, useValue: document }],
  });
  const fixture = TestBed.createComponent(PrintWorker);
  fixture.detectChanges();
  expect(fixture.nativeElement.querySelector('.pagination-source')).toBeTruthy();
  expect(fixture.nativeElement.querySelector('form, button, input')).toBeNull();
});
