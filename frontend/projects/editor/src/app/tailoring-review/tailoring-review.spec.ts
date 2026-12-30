import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Account } from 'core';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import type { DraftField } from '../fork-editor/draft-api';
import { fieldId } from '../fork-editor/draft-content';
import { TailoringReview } from './tailoring-review';

const workspace = '7ee17515-81a0-4ab6-a0eb-93e23ef28afb';
const draft = '837d8d74-f6ab-4115-baf9-c39685ab3dcf';
const job = 'b230c9b2-a59b-4f77-a73c-4b4909989944';
const item = '46b37af6-936e-49f2-b5a5-5cb805c3a8db';
const other = 'd898d34a-19c2-4290-ae77-8f50911b5e1c';
const lockedItem = '501c802e-baa5-4586-9e6f-ca184dfaa0e2';
const record = '77343c09-a1b0-4412-83a8-4a72e791de4a';
const one = 'bbbef284-c364-43d1-b36a-3a2a0e5a09a1';
const two = '36de09d0-9e8e-4636-9af2-b919870b29c9';

const field: DraftField = {
  item,
  key: 'overview',
  source: { record, version: 1 },
  base: 'Profile',
  replacement: null,
  hidden: false,
  locked: false,
  unavailable: false,
  allowsWording: true,
  review: null,
};
const criterion = {
  id: 1,
  topic: 'Deployment tooling',
  priority: 'Preferred',
  setting: 'HandsOn',
  needsReview: true,
  evidence: 'Unassessed',
};

function setup() {
  const tailor = vi.fn();
  const context = vi.fn(() =>
    of({
      version: 4,
      value: {
        id: job,
        label: 'Platform',
        role: 'Engineer',
        date: '2026-12-20',
        company: null,
        excludedRecords: [],
        description: 'Deployment tooling preferred',
      },
    }),
  );
  TestBed.configureTestingModule({
    providers: [{ provide: Account, useValue: { context, tailor } }],
  });
  const fixture = TestBed.createComponent(TailoringReview);
  const component = fixture.componentRef;
  component.setInput('workspace', workspace);
  component.setInput('draft', draft);
  component.setInput('application', job);
  component.setInput('version', 1);
  component.setInput('fields', [
    field,
    { ...field, item: other },
    { ...field, item: lockedItem, locked: true },
  ]);
  component.setInput('itemNames', {
    [item]: 'Dashboard',
    [other]: 'Release notes',
    [lockedItem]: 'Locked project',
  });
  component.setInput('recordNames', { [record]: 'Dashboard' });
  fixture.detectChanges();

  const root: HTMLElement = fixture.nativeElement;
  function button(label: string, within = root) {
    const control = Array.from(within.querySelectorAll('button')).find(
      (b) => b.textContent?.trim() === label,
    );
    if (!control) throw Error('Missing button ' + label);
    return control;
  }
  function click(label: string, within = root) {
    const control = button(label, within);
    if (control.disabled) throw Error('Disabled button ' + label);
    control.click();
    fixture.detectChanges();
  }
  function select(field: Pick<DraftField, 'item' | 'key'>) {
    const control = root.querySelector<HTMLSelectElement>('#suggestions-heading ~ .actions select');
    if (!control) throw Error('Missing field control');
    control.value = fieldId(field);
    control.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    return control;
  }
  return { fixture, component, tailor, context, root, button, click, select };
}

it('confirms interpreted filters before showing authorized evidence reasons and credential state', () => {
  const { root, tailor, context, button, click } = setup();
  expect(context).toHaveBeenCalledWith(workspace, 'jobs', job);
  tailor.mockReturnValueOnce(
    of({ applicationId: job, descriptionVersion: 4, criteria: [criterion] }),
  );
  click('Interpret job description');
  expect(tailor).toHaveBeenLastCalledWith(
    workspace,
    { job, action: 'requirements' },
    { descriptionVersion: 4 },
  );
  expect(button('Find evidence').disabled).toBe(true);
  expect(root.textContent).toContain('Hands-on experience');
  click('Confirm interpretation');
  tailor.mockReturnValueOnce(
    of({
      applicationId: job,
      descriptionVersion: 4,
      assessments: [
        {
          criterion: { ...criterion, needsReview: false, evidence: 'Related' },
          matches: [
            {
              record,
              field: 'overview',
              status: 'Related',
              reason: 'Coursework covers deployment tooling.',
              validity: 'Expired',
            },
          ],
        },
      ],
    }),
  );
  click('Find evidence');
  expect(tailor).toHaveBeenLastCalledWith(
    workspace,
    { draft, action: 'evidence/search' },
    {
      descriptionVersion: 4,
      criteria: [{ topic: 'Deployment tooling', priority: 'Preferred', setting: 'HandsOn' }],
      filters: { includeRelated: true },
    },
  );
  expect(root.textContent).toContain('Coursework covers deployment tooling.');
  expect(root.textContent).toContain('Credential Expired');
});

it('compares proposals independently, skips locked fields, and rejects a sibling after acceptance', () => {
  const { root, fixture, component, tailor, click, select, button } = setup();
  const reload = vi.fn();
  component.instance.reloadDraft.subscribe(reload);
  const control = select(field);
  expect(
    Array.from(control.options).find((option) => option.textContent?.includes('Locked project'))
      ?.disabled,
  ).toBe(true);
  const proposal = {
    id: one,
    item,
    key: field.key,
    draftVersion: 1,
    state: 'Pending',
    needsRefresh: false,
    sourceText: 'Profile',
    previousText: 'Old wording',
    text: 'Built deployment tooling.',
    reason: 'Faithful to the profile.',
  };
  tailor.mockReturnValueOnce(of(proposal));
  click('Generate suggestion');
  expect(root.textContent).toContain('Old wording');
  expect(root.textContent).toContain('Built deployment tooling.');
  select({ ...field, item: other });
  tailor.mockReturnValueOnce(
    of({ ...proposal, id: two, item: other, text: 'Maintained release notes.' }),
  );
  click('Generate suggestion');
  const cards = Array.from(root.querySelectorAll<HTMLElement>('#suggestions-heading ~ article'));
  expect(cards).toHaveLength(2);

  tailor.mockReturnValueOnce(of({ draftVersion: 2 }));
  click('Accept', cards[0]);
  expect(tailor).toHaveBeenLastCalledWith(
    workspace,
    { draft, proposal: one, action: 'decision' },
    { requestId: expect.any(String), action: 'accept', expectedDraftVersion: 1 },
  );
  expect(reload).toHaveBeenCalledOnce();
  component.setInput('version', 2);
  fixture.detectChanges();
  expect(cards[1].textContent).not.toContain('Maintained release notes.');
  expect(button('Accept', cards[1]).disabled).toBe(true);
  tailor.mockReturnValueOnce(of({ draftVersion: 2 }));
  click('Reject', cards[1]);
  expect(tailor).toHaveBeenLastCalledWith(
    workspace,
    { draft, proposal: two, action: 'decision' },
    { requestId: expect.any(String), action: 'reject', expectedDraftVersion: 2 },
  );
  expect(cards[1].textContent).toContain('Rejected');
});

it('withholds denied suggestions and retries an uncertain request with the same key', () => {
  const { root, tailor, click, select, button } = setup();
  select(field);
  tailor.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })));
  click('Generate suggestion');
  const first = tailor.mock.lastCall;
  tailor.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 404 })));
  click('Generate suggestion');
  expect(tailor.mock.lastCall).toEqual(first);
  expect(root.textContent).toContain('This field is no longer eligible');
  expect(button('Generate suggestion').disabled).toBe(true);
});
