import { TestBed } from '@angular/core/testing';
import { ComponentCorpus, CORPUS, type CorpusInput } from './component-corpus';

it('feeds the custom renderer only fields eligible for the recipient', () => {
  const input: CorpusInput = {
    entries: [
      {
        id: 'project',
        kind: 'Project',
        fields: { name: 'Visible name', overview: 'Hidden overview' },
        policies: {
          name: { visibility: 'Eligible', manualOnly: true },
          overview: { visibility: 'Hidden', manualOnly: false },
        },
      },
    ],
    recipe: {
      blocks: [
        { id: 'heading', version: 1, slots: { text: { field: 'name' } } },
        { id: 'text', version: 1, slots: { text: { field: 'overview' } } },
      ],
    },
    accent: '#244A82',
    local: '#165A54',
  };
  TestBed.configureTestingModule({ providers: [{ provide: CORPUS, useValue: input }] });
  const view = TestBed.createComponent(ComponentCorpus);
  view.detectChanges();
  const root: HTMLElement = view.nativeElement;
  const custom = root.querySelector('[aria-label="Custom component"]');
  expect(custom?.querySelector('h2')?.textContent).toBe('Visible name');
  expect(root.textContent).not.toContain('Hidden overview');
});
