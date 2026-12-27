import { TestBed } from '@angular/core/testing';
import { empty } from '../workflow';
import { ProfileForms } from './profile-forms';
import { catalog, dateErrors, kinds } from './records';

function setup() {
  const view = TestBed.createComponent(ProfileForms);
  view.componentRef.setInput('profile', empty);
  view.detectChanges();
  const root: HTMLElement = view.nativeElement;
  function click(text: string) {
    const button = Array.from(root.querySelectorAll('button')).find((b) =>
      b.textContent.trim().startsWith(text),
    );
    if (!button) throw Error('Missing ' + text);
    button.click();
    view.detectChanges();
  }
  function control(key: string) {
    const input = root.querySelector<HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement>(
      '[name="' + key + '"]',
    );
    if (!input) throw Error('Missing ' + key);
    return input;
  }
  function type(key: string, value: string) {
    const input = control(key);
    input.value = value;
    input.dispatchEvent(new Event(input.tagName === 'SELECT' ? 'change' : 'input'));
    view.detectChanges();
  }
  const entries = () => view.componentInstance.profile().entries;
  return { click, type, entries, control, root, view };
}

it('keeps incomplete sections without inventing employment or rendering private values', () => {
  const { click, type, entries, control, root } = setup();
  type('displayName', 'Student');
  click('Education');
  type('end', '2028');
  type('notes', 'Private test');
  expect(root.querySelector('aside')?.textContent).not.toContain('Private test');
  click('Projects');
  type('name', 'Prototype');
  click('Education');
  expect(control('end').value).toBe('2028');
  expect(control('notes').value).toBe('Private test');
  expect(entries().map((e) => e.kind)).toEqual(['About', 'Education', 'Project']);
  expect(entries()[1].fields).not.toHaveProperty('start');
});
it('warns about duplicate roles and keeps both plus independently linked achievements', () => {
  const { click, type, entries, control, root, view } = setup();
  click('Employment');
  type('employer', 'Acme');
  type('title', 'Engineer');
  type('start', '2023');
  click('+ Add role');
  type('employer', ' acme ');
  type('title', 'ENGINEER');
  type('start', '2023');
  expect(root.querySelector('[role=alert]')?.textContent).toContain('same employer');
  click('Keep both');
  expect(root.querySelector('[role=alert]')).toBeNull();
  const role = entries()[1];
  expect(entries()[0].id).not.toBe(role.id);
  click('+ Add achievement');
  type('text', 'First');
  type('evidence', 'Private link');
  expect(root.querySelector('aside')?.textContent).not.toContain('Private link');
  expect(control('parentId').value).toBe(role.id);
  const first = entries()[2];
  click('+ Add achievement');
  type('text', 'Second');
  const picker = root.querySelector<HTMLSelectElement>('.panel select:not([name])')!;
  expect(picker.value).toBe(entries()[3].id);
  picker.value = first.id;
  picker.dispatchEvent(new Event('change'));
  view.detectChanges();
  expect(control('text').value).toBe('First');
  type('text', 'Revised');
  expect(entries()[2]).toMatchObject({
    id: first.id,
    parentId: role.id,
    fields: { text: 'Revised' },
  });
  expect(entries()[3].fields['text']).toBe('Second');
  expect(entries()[2].fields).not.toHaveProperty('result');
});
it('retains invalid dates across navigation, points to the field error and accepts correction', () => {
  const { click, type, control, root } = setup();
  click('Employment');
  type('start', '2024-06');
  type('end', '2024-05');
  expect(control('end').getAttribute('aria-invalid')).toBe('true');
  expect(control('end').getAttribute('aria-describedby')).toBe(
    root.querySelector('[role=alert]')?.id,
  );
  click('Education');
  click('Employment');
  expect(control('end').value).toBe('2024-05');
  expect(control('start').value).toBe('2024-06');
  type('end', '2024');
  expect(root.querySelector('[role=alert]')).toBeNull();
  type('ongoing', 'true');
  expect(root.querySelector('[role=alert]')).not.toBeNull();
  type('end', '');
  expect(root.querySelector('[role=alert]')).toBeNull();
});
it('supports typed fields for every record family without creating blank entries on navigation', () => {
  const { click, control, entries } = setup();
  for (const kind of kinds) {
    click(catalog[kind].title);
    for (const field of catalog[kind].fields)
      expect(control(field.key).labels?.[0].textContent).toContain(field.label);
  }
  expect(entries()).toEqual([]);
});
it.each([
  ['2023-02-29', false],
  ['2024-02-29', true],
  ['2024-13', false],
  ['0000', false],
  ['2025', true],
] as const)('validates partial calendar value %s', (issued, valid) => {
  const errors = dateErrors({ kind: 'Certification', id: 'test', fields: { issued } });
  expect(!errors['issued']).toBe(valid);
});
it('distinguishes unknown expiry from contradictory certificate dates', () => {
  const entry = { id: 'certificate', kind: 'Certification' as const, fields: { issued: '2026' } };
  expect(dateErrors(entry)).toEqual({});
  expect(dateErrors({ ...entry, fields: { issued: '2026', expiry: '2025' } })['expiry']).toContain(
    'before',
  );
  expect(
    dateErrors({ ...entry, fields: { nonExpiring: 'true', expiry: '2027' } })['expiry'],
  ).toContain('Clear');
});
