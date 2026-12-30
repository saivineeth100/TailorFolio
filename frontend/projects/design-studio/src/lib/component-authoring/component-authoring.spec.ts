import { TestBed } from '@angular/core/testing';
import { ComponentAuthoring, type ComponentWrite } from './component-authoring';
import type { StudioLibrary } from '../design';

it('previews synthetic data and emits field selectors without personal content', () => {
  const fixture = TestBed.createComponent(ComponentAuthoring);
  const library: StudioLibrary = {
    templates: [],
    themes: [],
    components: [],
    fonts: [],
    records: [
      {
        kind: 'Project',
        component: 'project-record',
        componentVersion: 1,
        name: 'Project record',
        variants: [],
        primitives: [
          {
            id: 'text',
            version: 1,
            slots: [
              { name: 'text', required: true, choices: [{ field: 'overview', editable: true }] },
            ],
          },
        ],
      },
    ],
  };
  fixture.componentRef.setInput('library', library);
  const writes: ComponentWrite[] = [];
  fixture.componentInstance.write.subscribe((value) => writes.push(value));
  const root: HTMLElement = fixture.nativeElement;
  function click(label: string) {
    root.querySelectorAll('button').forEach((button) => {
      if (button.textContent?.trim() === label) button.click();
    });
    fixture.detectChanges();
  }
  fixture.detectChanges();
  const search = root.querySelector<HTMLInputElement>('input[type=search]')!;
  search.value = 'Heading';
  search.dispatchEvent(new Event('input'));
  fixture.detectChanges();
  expect(root.querySelector('.palette button')).toBeNull();
  search.value = 'tex';
  search.dispatchEvent(new Event('input'));
  fixture.detectChanges();
  click('Text');
  const name = root.querySelector<HTMLInputElement>('input[maxlength]');
  if (!name) throw new Error('Missing name input');
  name.value = 'Project detail';
  name.dispatchEvent(new Event('input'));
  fixture.detectChanges();
  expect(root.querySelector('tf-document-preview')?.textContent).toContain('Sample overview');
  const example = root.querySelector<HTMLTextAreaElement>('.inspector textarea')!;
  example.value = 'A longer draft example';
  example.dispatchEvent(new Event('input'));
  fixture.detectChanges();
  expect(root.querySelector('tf-document-preview')?.textContent).toContain(example.value);
  click('Save component');
  expect(JSON.stringify(writes)).not.toContain(example.value);
  expect(writes[0]?.definition).toEqual({
    schemaVersion: 1,
    name: 'Project detail',
    recordKind: 'Project',
    blocks: [{ id: 'text', version: 1, slots: { text: { field: 'overview', editable: true } } }],
  });
  expect(JSON.stringify(writes)).not.toContain('Sample overview');
});
