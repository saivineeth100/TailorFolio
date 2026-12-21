import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { examples, fork, mira, project } from './workflow';

function demo() {
  const view = TestBed.createComponent(App);
  const root: HTMLElement = view.nativeElement;
  view.detectChanges();
  function click(text: string) {
    const target = Array.from(root.querySelectorAll('button')).find((button) =>
      button.textContent?.includes(text),
    );
    if (!target) throw Error('Button missing');
    target.click();
    view.detectChanges();
  }
  function type(selector: string, value: string) {
    const control = root.querySelector<HTMLInputElement>(selector);
    if (!control) throw Error('Control missing');
    control.value = value;
    control.dispatchEvent(new Event('input'));
    view.detectChanges();
  }
  return { root, click, type };
}
it('keeps the master and sibling unchanged and resets only the chosen wording', () => {
  const { root, click, type } = demo();
  click('Platform engineer');
  expect(root.querySelector('[role=status]')?.textContent).toContain('Draft #1 only');
  type('textarea', 'Local wording');
  click('Projects');
  type('textarea', 'Local project');
  click('Reset to original');
  expect(root.querySelector('textarea')?.value).toBe(mira.values.project);
  click('My resumes');
  click('Team lead');
  expect(root.querySelector('textarea')?.value).toBe(examples[1].edits.summary);
  click('My resumes');
  click('Master profile');
  expect(root.querySelector('textarea')?.value).toBe(mira.values.summary);
  type('textarea', 'New source');
  click('My resumes');
  click('Platform engineer');
  expect(root.querySelector('textarea')?.value).toBe('Local wording');
  expect(root.querySelector('details')?.textContent).toContain('New source');
});
it('creates from incomplete data without exposing notes or job instructions', () => {
  const { root, click, type } = demo();
  click('Start empty');
  click('Clear and start');
  type('input', 'Student');
  type('label:last-child textarea', 'Owner only');
  click('My resumes');
  click('Create a resume');
  type('input', 'Intern');
  type('textarea', 'Private job');
  click('Create draft');
  expect(root.querySelector('dialog h1')?.textContent).toBe('Student');
  expect(root.querySelector('dialog h2')).toBeNull();
  expect(root.querySelector('dialog')?.textContent).not.toMatch(/Owner only|Private job|Mira/);
});
it('copies a direct binding and projects only visible content', () => {
  const copy = fork(examples[0], 3, 'Copy', 'Employer', 'Internal description');
  expect(copy.source).toBe(mira.values);
  expect(copy.version).toBe(mira.version);
  expect(project(mira, copy)).toEqual(project(mira, examples[0]));
  expect(JSON.stringify(project(mira, copy))).not.toMatch(
    /Internal description|Client contact|Employer|version/,
  );
});
