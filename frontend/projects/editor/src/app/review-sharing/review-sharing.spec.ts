import { TestBed } from '@angular/core/testing';
import { Account } from 'core';
import { of } from 'rxjs';
import { ReviewSharing } from './review-sharing';

it('loads revision history and prevents review while there are unsaved edits', () => {
  const reviewSharing = vi.fn().mockReturnValue(of([]));
  TestBed.configureTestingModule({
    providers: [{ provide: Account, useValue: { reviewSharing } }],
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
