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
  function compare() {
    root.querySelector('summary')?.click();
    expect(root.querySelector('details')?.open).toBe(true);
  }
  return { root, click, type, compare };
}
it('shows the current edit scope and temporary destination throughout draft creation', () => {
  const { root, click, type } = demo();
  function checkScope(scope: string) {
    const status = root.querySelector('[role=status]')?.textContent;
    expect(status).toContain(scope);
    expect(status).toContain('this tab until reload');
  }
  click('Master profile');
  checkScope('Master profile only');
  click('My resumes');
  click('Create a resume');
  type('input', 'Architect');
  expect(root.querySelector('.destination')?.textContent).toContain(
    'New private draft - This tab only until reload',
  );
  click('Create draft');
  checkScope('only - Architect');
  click('Projects');
  checkScope('only - Architect');
});
it('keeps the master and sibling unchanged and resets only the chosen wording', () => {
  const { root, click, type, compare } = demo();
  click('Platform engineer');
  expect(root.querySelector('[role=status]')?.textContent).toContain('Draft #1 only');
  type('textarea', 'Local wording');
  click('Projects');
  type('textarea', 'Local project');
  expect(root.querySelector('.preview')?.textContent).toContain('Local project');
  compare();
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
  compare();
  expect(root.querySelector('details')?.textContent).toContain(mira.values.summary);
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
  for (const selector of ['.preview', 'dialog']) {
    const page = root.querySelector(selector + ' tf-resume-page');
    expect(page?.querySelector('h1')?.textContent).toBe('Student');
    expect(page?.querySelector('h2')).toBeNull();
    expect(page?.textContent).not.toMatch(/Owner only|Private job|Mira/);
  }
});
it('keeps the accepted version and edits when projecting a copy after profile changes', () => {
  const copy = fork(examples[0], 3, 'Copy', 'Employer', 'Internal description');
  const updated = {
    ...mira,
    version: mira.version + 1,
    values: { ...mira.values, name: 'New name', education: 'New qualification' },
  };
  expect(copy.version).toBe(mira.version);
  expect(project(updated, copy)).toStrictEqual({
    name: mira.values.name,
    email: mira.values.email,
    sections: [
      { heading: 'Summary', text: examples[0].edits.summary },
      { heading: 'Projects', text: examples[0].edits.project },
      { heading: 'Achievements', text: examples[0].edits.achievement },
      { heading: 'Education', text: mira.values.education },
    ],
  });
});
