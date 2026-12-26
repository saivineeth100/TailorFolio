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
  expect(root.querySelector('.unplaced')?.textContent).toContain('Choose a location');
  const button = [...root.querySelectorAll('button')].find(
    (entry) => entry.textContent?.trim() === 'Place item',
  );
  button?.click();
  expect(changes[0]?.unplaced).toEqual([]);
  expect(changes[0]?.nodes[0].children).toEqual([{ node: 'project', slot: 5 }]);
  expect(changes[0]?.nodes[1].placement).toBe('place');
});
