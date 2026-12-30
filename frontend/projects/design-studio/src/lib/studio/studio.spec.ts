import { TestBed } from '@angular/core/testing';
import { Studio } from './studio';
import type { DraftDesign, StudioLibrary } from '../design';

it('restores an unplaced node without changing its placement identity', () => {
  const fixture = TestBed.createComponent(Studio);
  const design: DraftDesign = {
    schema: 1,
    root: 'root',
    unplaced: ['project'],
    nodes: [
      { id: 'root', component: 'stack', componentVersion: 1, children: [] },
      {
        id: 'project',
        component: 'project-record',
        componentVersion: 1,
        children: [],
        placement: 'place',
      },
    ],
  };
  const library: StudioLibrary = {
    templates: [],
    themes: [],
    components: [],
    records: [],
    fonts: [],
  };
  fixture.componentRef.setInput('design', design);
  fixture.componentRef.setInput('library', library);
  fixture.componentRef.setInput('items', []);
  fixture.componentRef.setInput('review', [{ node: 'project', reason: 'NeedsPlacement' }]);
  const changes: DraftDesign[] = [];
  fixture.componentInstance.designChange.subscribe((value) => changes.push(value));
  fixture.detectChanges();
  const root: HTMLElement = fixture.nativeElement;
  expect(root.textContent).toContain('Choose a location');
  const destination = root.querySelector<HTMLSelectElement>('.unplaced select')!;
  destination.value = 'root';
  destination.dispatchEvent(new Event('change'));
  expect(changes[0]?.unplaced).toEqual([]);
  expect(changes[0]?.nodes[0].children).toEqual([{ node: 'project', slot: 5 }]);
  expect(changes[0]?.nodes[1].placement).toBe('place');
});

it('offers only the variants returned for the selected component version', () => {
  const fixture = TestBed.createComponent(Studio);
  const design: DraftDesign = {
    schema: 1,
    root: 'root',
    unplaced: [],
    nodes: [
      {
        id: 'root',
        component: 'stack',
        componentVersion: 1,
        children: [{ node: 'role', slot: 5 }],
      },
      {
        id: 'role',
        item: 'job',
        placement: 'placement',
        component: 'catalog-record',
        componentVersion: 3,
        children: [],
      },
    ],
  };
  const record = {
    kind: 'Employment',
    component: 'catalog-record',
    name: 'Catalog record',
    primitives: [],
  };
  const library: StudioLibrary = {
    components: [],
    fonts: [],
    themes: [],
    templates: [],
    records: [
      { ...record, componentVersion: 2, variants: [{ id: 'old', label: 'Old choice' }] },
      { ...record, componentVersion: 3, variants: [{ id: 'seed', label: 'Seeded choice' }] },
    ],
  };
  fixture.componentRef.setInput('design', design);
  fixture.componentRef.setInput('items', [{ id: 'job', kind: 'Employment', fields: [] }]);
  fixture.componentRef.setInput('library', library);
  fixture.detectChanges();
  const root: HTMLElement = fixture.nativeElement;
  root.querySelectorAll<HTMLButtonElement>('.segments button')[1].click();
  fixture.detectChanges();
  const button = [...root.querySelectorAll<HTMLButtonElement>('.tree button')].find((node) =>
    node.textContent?.includes('Catalog record'),
  );
  expect(button).toBeDefined();
  button?.click();
  fixture.detectChanges();
  expect(root.textContent).toContain('Seeded choice');
  expect(root.textContent).not.toContain('Old choice');
});

it('selects a role in the preview and edits its own style separately from the section default', () => {
  const fixture = TestBed.createComponent(Studio);
  const design: DraftDesign = {
    schema: 1,
    root: 'experience',
    unplaced: [],
    nodes: [
      {
        id: 'experience',
        component: 'section',
        componentVersion: 1,
        labelKey: 'experience',
        sectionDefault: {
          component: { id: 'catalog-role', version: 1 },
          variant: 'compact-choice',
        },
        children: [{ node: 'role' }],
      },
      {
        id: 'role',
        component: 'catalog-role',
        componentVersion: 1,
        placement: 'position',
        item: 'item',
        children: [],
      },
    ],
  };
  const library: StudioLibrary = {
    templates: [],
    themes: [],
    fonts: [],
    components: [],
    records: [
      {
        kind: 'Employment',
        component: 'catalog-role',
        componentVersion: 1,
        name: 'Role',
        styleScopeLabel: 'This role',
        primitives: [],
        variants: [
          { id: 'plain-choice', label: 'Plain' },
          { id: 'compact-choice', label: 'Compact' },
        ],
      },
    ],
  };
  fixture.componentRef.setInput('design', design);
  fixture.componentRef.setInput('library', library);
  fixture.componentRef.setInput('items', [{ id: 'item', kind: 'Employment', fields: [] }]);
  fixture.componentRef.setInput('preview', {
    owner: {
      root: {
        handle: 'record',
        role: 'Article',
        style: {},
        children: [
          { handle: 'role-title', role: 'Heading', text: 'Role title', style: {}, children: [] },
          { handle: 'description', role: 'Text', text: 'Job details', style: {}, children: [] },
        ],
      },
      page: {},
      destinations: [],
    },
    ownerReferences: ['role-title', 'description'].map((handle) => ({
      handle,
      node: { value: 'role' },
    })),
    diagnostics: [],
  });
  let edited = design;
  fixture.componentInstance.designChange.subscribe((next) => {
    edited = next;
    fixture.componentRef.setInput('design', next);
  });
  fixture.detectChanges();
  const root: HTMLElement = fixture.nativeElement;
  const blocks = root.querySelectorAll<HTMLButtonElement>('tf-document-preview button');
  expect(blocks.length).toBe(2);
  blocks[1].click();
  fixture.detectChanges();
  expect(root.querySelector('tf-document-preview .highlighted')?.textContent).toContain(
    'Role title',
  );
  expect(root.textContent).toContain('This role');
  expect(root.textContent).toContain('Inherit Compact');
  const choice = [...root.querySelectorAll('select')].find((option) =>
    option.parentElement?.textContent?.includes('This role'),
  );
  if (!choice) throw new Error('The role style selector is missing.');
  choice.value = 'plain-choice';
  choice.dispatchEvent(new Event('change'));
  fixture.detectChanges();
  expect(edited.nodes[1].variant).toBe('plain-choice');
  expect(edited.nodes[0].sectionDefault).toEqual(design.nodes[0].sectionDefault);
  const reset = [...root.querySelectorAll('button')].find(
    (button) => button.textContent?.trim() === 'Reset to inherited',
  );
  reset?.click();
  fixture.detectChanges();
  expect(edited.nodes[1].variant).toBeNull();
  expect(root.textContent).toContain('Previewing Compact');
});

it('puts the clicked field first and keeps protected and unrelated wording out of edits', () => {
  const fixture = TestBed.createComponent(Studio);
  fixture.componentRef.setInput('design', {
    schema: 1,
    root: 'role',
    unplaced: [],
    nodes: [
      { id: 'role', item: 'job', component: 'catalog-role', componentVersion: 1, children: [] },
    ],
  });
  fixture.componentRef.setInput('library', {
    templates: [],
    themes: [],
    fonts: [],
    components: [],
    records: [],
  });
  fixture.componentRef.setInput('items', [
    { id: 'job', kind: 'Employment', fields: ['company', 'description', 'hidden'] },
  ]);
  const description = {
    item: 'job',
    key: 'description',
    label: 'Description',
    value: 'Job details',
    saved: 'Job details',
    editable: true,
  };
  fixture.componentRef.setInput('wording', {
    pending: false,
    validation: '',
    fields: [
      { ...description, item: 'other', value: 'Another job' },
      {
        item: 'job',
        key: 'company',
        label: 'Company',
        value: 'Example',
        saved: 'Example',
        editable: false,
      },
      description,
    ],
  });
  fixture.componentRef.setInput('preview', {
    owner: {
      root: { handle: 'summary', role: 'Text', text: 'Job details', style: {}, children: [] },
      page: {},
      destinations: [],
    },
    ownerReferences: [
      {
        handle: 'summary',
        node: { value: 'role' },
        field: { item: { value: 'job' }, key: { value: 'description' } },
      },
    ],
    diagnostics: [],
  });
  const changes: unknown[] = [];
  fixture.componentInstance.editField.subscribe((change) => changes.push(change));
  fixture.detectChanges();
  const root: HTMLElement = fixture.nativeElement;
  root.querySelector<HTMLButtonElement>('tf-document-preview button')!.click();
  fixture.detectChanges();
  const fields = root.querySelectorAll<HTMLTextAreaElement>('.wording-field textarea');
  expect([...fields].map((field) => field.value)).toEqual(['Job details', 'Example']);
  expect(fields[1].readOnly).toBe(true);
  fields[0].value = 'Updated';
  fields[0].dispatchEvent(new Event('input'));
  expect(changes).toEqual([{ item: 'job', key: 'description', value: 'Updated' }]);
});
