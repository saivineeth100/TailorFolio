import { TestBed } from '@angular/core/testing';
import { Account } from 'core';
import { of } from 'rxjs';
import { ReviewSharing } from './review-sharing';

it('loads revision history and prevents review while there are unsaved edits', () => {
  const reviewSharing = vi.fn().mockReturnValue(of([]));
  TestBed.configureTestingModule({
    providers: [
      {
        provide: Account,
        useValue: { reviewSharing, session: () => ({ page: 'editor', roles: ['User'] }) },
      },
    ],
  });
  const fixture = TestBed.createComponent(ReviewSharing);
  fixture.componentRef.setInput('workspace', 'workspace');
  fixture.componentRef.setInput('draft', 'draft');
  fixture.componentRef.setInput('draftVersion', 1);
  fixture.componentRef.setInput('blocked', true);
  fixture.detectChanges();

  expect(reviewSharing).toHaveBeenCalledExactlyOnceWith(
    'workspace',
    'draft',
    'history',
    undefined,
    undefined,
    undefined,
  );
  const root: HTMLElement = fixture.nativeElement;
  const review = Array.from(root.querySelectorAll('button')).find(
    (button) => button.textContent.trim() === 'Review saved draft',
  );
  expect(review?.disabled).toBe(true);
  expect(root.textContent).toContain('Save or resolve your draft edits');
});

it('saves only a missing default design and advances the draft before review', () => {
  const draft = '08360b71-32f6-4eb1-9f85-a95813a46fbb';
  const design = { schema: 1, root: 'root', nodes: [], unplaced: [] };
  const reference = { draft, draftVersion: 2, version: 1 };
  const studio = vi
    .fn()
    .mockReturnValueOnce(
      of({ reference: { draft, draftVersion: 1, version: 0 }, design, items: [] }),
    )
    .mockReturnValueOnce(of(reference))
    .mockReturnValueOnce(of({ reference, design, items: [] }));
  const reviewSharing = vi
    .fn()
    .mockReturnValueOnce(of([]))
    .mockReturnValue(
      of({ reference, recipient: null, approval: null, error: null, diagnostics: [] }),
    );
  TestBed.configureTestingModule({
    providers: [
      {
        provide: Account,
        useValue: { studio, reviewSharing, session: () => ({ page: 'editor', roles: ['User'] }) },
      },
    ],
  });
  const fixture = TestBed.createComponent(ReviewSharing);
  fixture.componentRef.setInput('workspace', 'workspace');
  fixture.componentRef.setInput('draft', draft);
  fixture.componentRef.setInput('draftVersion', 1);
  const saved = vi.fn();
  fixture.componentInstance.layoutSaved.subscribe(saved);
  fixture.detectChanges();
  const root: HTMLElement = fixture.nativeElement;
  const button = () =>
    Array.from(root.querySelectorAll('button')).find(
      (b) => b.textContent.trim() === 'Review saved draft',
    );
  button()?.click();
  expect(saved).toHaveBeenCalledWith(2);
  expect(studio).toHaveBeenNthCalledWith(
    2,
    'workspace',
    'design',
    { draft },
    expect.objectContaining({ expectedVersion: 1, design }),
  );
  fixture.componentRef.setInput('draftVersion', 2);
  fixture.detectChanges();
  button()?.click();
  expect(studio).toHaveBeenCalledTimes(3);
  expect(reviewSharing).toHaveBeenCalledTimes(3);
});

it('requires confirmation and publishes only the selected approved revision with the current token', () => {
  const draft = '08360b71-32f6-4eb1-9f85-a95813a46fbb';
  const id = 'd7165180-32f6-4eb1-9f85-a95813a46fbb';
  const publicationId = '650c63c4-e0f3-46c2-893e-cbcfe374353b';
  const revision = {
    id,
    draft,
    number: 3,
    draftVersion: 4,
    designVersion: 1,
    created: '2026-12-01T00:00:00Z',
  };
  const reviewSharing = vi
    .fn()
    .mockReturnValueOnce(of({ publicationId, revisionId: null }))
    .mockReturnValueOnce(of([revision]))
    .mockReturnValueOnce(
      of({ publicationId: '6dd20eff-976e-4f60-93c7-223e50f70e87', revisionId: id }),
    );
  TestBed.configureTestingModule({
    providers: [
      {
        provide: Account,
        useValue: { reviewSharing, session: () => ({ page: 'editor', roles: ['Admin', 'User'] }) },
      },
    ],
  });
  const fixture = TestBed.createComponent(ReviewSharing);
  fixture.componentRef.setInput('workspace', 'workspace');
  fixture.componentRef.setInput('draft', draft);
  fixture.componentRef.setInput('draftVersion', 4);
  fixture.detectChanges();
  fixture.componentInstance['selected'].set(revision);
  fixture.detectChanges();
  const root: HTMLElement = fixture.nativeElement;
  const click = (label: string) => {
    const buttons = Array.from(root.querySelectorAll('button')).filter(
      (b) => b.textContent.trim() === label,
    );
    expect(buttons).toHaveLength(1);
    buttons[0].click();
    fixture.detectChanges();
  };
  click('Set as default resume');
  click('Cancel');
  click('Set as default resume');
  expect(reviewSharing).toHaveBeenCalledTimes(2);
  click('Publish revision 3');
  expect(reviewSharing).toHaveBeenLastCalledWith('workspace', draft, 'publish-homepage', id, {
    expectedPublication: publicationId,
  });
  expect(root.textContent).toContain('Homepage default');
});
