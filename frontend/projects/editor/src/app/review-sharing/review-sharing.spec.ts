import { provideRouter } from '@angular/router';
import { TestBed } from '@angular/core/testing';
import { Account } from 'core';
import { of, Subject } from 'rxjs';
import { ReviewSharing } from './review-sharing';

const cover = {
  formatVersion: 1,
  document: {
    root: { handle: 'root', role: 'Document', children: [], style: {} },
    page: {},
    destinations: [],
  },
};

it('loads revision history and prevents review while there are unsaved edits', () => {
  const reviewSharing = vi.fn().mockReturnValue(of([]));
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      {
        provide: Account,
        useValue: {
          activeSpace: () => undefined,
          canEdit: () => true,
          canShare: () => true,
          canApprove: () => true,
          studio: () => of(cover),
          reviewSharing,
          session: () => ({ page: 'editor', roles: ['User'] }),
        },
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
    .mockReturnValueOnce(of(cover))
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
      provideRouter([]),
      {
        provide: Account,
        useValue: {
          activeSpace: () => undefined,
          canEdit: () => true,
          canShare: () => true,
          canApprove: () => true,
          studio,
          reviewSharing,
          session: () => ({ page: 'editor', roles: ['User'] }),
        },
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
  expect(studio).toHaveBeenCalledExactlyOnceWith('workspace', 'cover', { draft });
  expect(fixture.componentInstance['preview']()).toEqual(cover.document);
  expect(saved).not.toHaveBeenCalled();
  button()?.click();
  expect(saved).toHaveBeenCalledWith(2);
  expect(studio).toHaveBeenNthCalledWith(
    3,
    'workspace',
    'design',
    { draft },
    expect.objectContaining({ expectedVersion: 1, design }),
  );
  fixture.componentRef.setInput('draftVersion', 2);
  fixture.detectChanges();
  fixture.componentInstance['reviewDraft']();
  expect(studio).toHaveBeenCalledTimes(4);
  expect(reviewSharing).toHaveBeenCalledTimes(3);
});

it('opens the recipient preview while history is pending and keeps it if history fails', () => {
  const reference = { draft: '08360b71-32f6-4eb1-9f85-a95813a46fbb', draftVersion: 4, version: 2 };
  const history = new Subject<unknown>();
  const reviewSharing = vi
    .fn()
    .mockReturnValueOnce(history)
    .mockReturnValueOnce(
      of({
        reference,
        recipient: cover,
        approval: null,
        error: null,
        diagnostics: [],
      }),
    );
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      {
        provide: Account,
        useValue: {
          activeSpace: () => undefined,
          canEdit: () => true,
          canApprove: () => true,
          canShare: () => true,
          reviewSharing,
          session: () => ({ page: 'editor', roles: ['User'] }),
        },
      },
    ],
  });
  const fixture = TestBed.createComponent(ReviewSharing);
  fixture.componentRef.setInput('workspace', 'workspace');
  fixture.componentRef.setInput('draft', reference.draft);
  fixture.componentRef.setInput('draftVersion', 4);
  fixture.componentRef.setInput('savedReference', reference);
  fixture.detectChanges();
  expect(reviewSharing).toHaveBeenLastCalledWith(
    'workspace',
    reference.draft,
    'review',
    undefined,
    {
      paper: 0,
      approvedManual: [],
    },
  );
  expect(fixture.componentInstance['currentReview']()?.reference).toEqual(reference);
  history.error(new Error('offline'));
  fixture.detectChanges();
  expect(fixture.nativeElement.textContent).toContain('Could not load revision history');
  expect(fixture.componentInstance['preview']()).toEqual(cover.document);
  expect(reviewSharing).toHaveBeenCalledTimes(2);
});

it('renews a saved draft review only when active and unblocked, keeping paper but clearing approvals', () => {
  const draft = '08360b71-32f6-4eb1-9f85-a95813a46fbb';
  const design = { schema: 1, root: 'root', nodes: [], unplaced: [] };
  const first = { draft, draftVersion: 1, version: 1 };
  const next = { draft, draftVersion: 2, version: 2 };
  const studio = vi
    .fn()
    .mockReturnValueOnce(of({ reference: first, design, items: [] }))
    .mockReturnValue(of({ reference: next, design, items: [] }));
  const result = { recipient: null, approval: null, error: null, diagnostics: [] };
  const reviewSharing = vi
    .fn()
    .mockReturnValueOnce(of([]))
    .mockReturnValueOnce(of({ ...result, reference: first }))
    .mockReturnValueOnce(of({ ...result, reference: first }))
    .mockReturnValueOnce(of({ ...result, reference: next }))
    .mockReturnValue(of({ ...result, reference: first }));
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      {
        provide: Account,
        useValue: {
          activeSpace: () => undefined,
          canEdit: () => true,
          canShare: () => true,
          canApprove: () => true,
          studio,
          reviewSharing,
          session: () => ({ page: 'editor', roles: ['User'] }),
        },
      },
    ],
  });
  const fixture = TestBed.createComponent(ReviewSharing);
  const component = fixture.componentInstance;
  fixture.componentRef.setInput('workspace', 'workspace');
  fixture.componentRef.setInput('draft', draft);
  fixture.componentRef.setInput('draftVersion', 1);
  fixture.componentRef.setInput('savedReference', first);
  fixture.detectChanges();
  expect(component['currentReview']()?.reference).toEqual(first);
  component['setPaper']('1');
  component['approvedManual'].set([{ item: 'entry', field: 'text' }]);
  fixture.componentRef.setInput('activeView', false);
  fixture.componentRef.setInput('draftVersion', 2);
  fixture.detectChanges();
  expect(component['currentReview']()).toBeNull();
  expect(studio).toHaveBeenCalledTimes(1);
  fixture.componentRef.setInput('blocked', true);
  fixture.componentRef.setInput('activeView', true);
  fixture.detectChanges();
  expect(studio).toHaveBeenCalledTimes(1);
  fixture.componentRef.setInput('blocked', false);
  fixture.detectChanges();
  expect(component['currentReview']()?.reference).toEqual(next);
  expect(reviewSharing).toHaveBeenLastCalledWith('workspace', draft, 'review', undefined, {
    paper: 1,
    approvedManual: [],
  });
  fixture.componentRef.setInput('activeView', false);
  fixture.detectChanges();
  fixture.componentRef.setInput('activeView', true);
  fixture.detectChanges();
  expect(studio).toHaveBeenCalledTimes(2);

  // An obsolete response must not trigger a review loop.
  component['reviewDraft']();
  fixture.detectChanges();
  expect(component['currentReview']()).toBeNull();
  expect(component['message']()).toContain('Could not review');
  expect(studio).toHaveBeenCalledTimes(3);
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
      provideRouter([]),
      {
        provide: Account,
        useValue: {
          activeSpace: () => undefined,
          canEdit: () => true,
          canShare: () => true,
          canApprove: () => true,
          studio: () => of(cover),
          reviewSharing,
          session: () => ({ page: 'editor', roles: ['Admin', 'User'] }),
        },
      },
    ],
  });
  const fixture = TestBed.createComponent(ReviewSharing);
  fixture.componentRef.setInput('workspace', 'workspace');
  fixture.componentRef.setInput('draft', draft);
  fixture.componentRef.setInput('draftVersion', 4);
  fixture.detectChanges();
  expect(fixture.nativeElement.querySelector('.publication')).toBeNull();
  fixture.componentInstance['selectRevision'](revision, null, []);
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

it('keeps measurement and destination decisions separate per issued copy', () => {
  const draft = '08360b71-32f6-4eb1-9f85-a95813a46fbb';
  const revision = {
    id: 'd7165180-32f6-4eb1-9f85-a95813a46fbb',
    draft,
    number: 1,
    draftVersion: 1,
    designVersion: 1,
    created: '2026-12-01T00:00:00Z',
  };
  const copyIds = ['9700f9d5-7dc2-48c2-91b4-2974cd234ab9', '8ee9819b-2590-42b5-b733-a08a25d5deb2'];
  const occurrence = 'c5200d93-7fb2-43e8-a03e-071bc87792c4';
  const destination = 'https://example.invalid/project';
  const requested = {
    requested: 'WebActivity',
    policyVersion: 3,
    collectionVersion: 1,
    status: 'Requested',
    disabledAt: null,
  };
  const disabled = {
    ...requested,
    status: 'Disabled',
    collectionVersion: 2,
    disabledAt: '2026-12-01T00:00:00Z',
  };
  const link = {
    occurrence,
    slot: 'portfolio',
    destination,
    mode: 'Unmeasured',
    redirectPath: '/l/' + 'a'.repeat(64),
    disabled: false,
  };
  const reviewSharing = vi
    .fn()
    .mockReturnValueOnce(of([revision]))
    .mockImplementation((_workspace, _draft, _route, _resource, request: { expiresAt: string }) => {
      const index = reviewSharing.mock.calls.length - 2;
      return of({
        id: copyIds[index],
        revision: revision.id,
        sharePath: '/r/' + (index ? 'b' : 'a').repeat(64),
        expiresAt: request.expiresAt,
        revokedAt: null,
        pdfReady: false,
      });
    });
  const measurementPolicy = vi
    .fn()
    .mockReturnValue(of({ available: true, automatic: true, pdfLinks: true }));
  const deliveryControls = vi
    .fn()
    .mockReturnValueOnce(of(requested))
    .mockReturnValueOnce(of([link]))
    .mockReturnValueOnce(of(disabled))
    .mockReturnValueOnce(of(null))
    .mockReturnValueOnce(of([{ ...link, disabled: true }]));
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      {
        provide: Account,
        useValue: {
          activeSpace: () => undefined,
          canEdit: () => true,
          canShare: () => true,
          canApprove: () => true,
          reviewSharing,
          measurementPolicy,
          deliveryControls,
          session: () => ({ page: 'editor', roles: ['User'] }),
        },
      },
    ],
  });
  const fixture = TestBed.createComponent(ReviewSharing);
  fixture.componentRef.setInput('workspace', 'workspace');
  fixture.componentRef.setInput('draft', draft);
  fixture.componentRef.setInput('draftVersion', 1);
  fixture.componentRef.setInput('activeView', false);
  fixture.detectChanges();
  fixture.componentInstance['selectRevision'](
    revision,
    {
      root: { handle: 'root', role: 'Document', children: [], style: {} },
      page: {},
      destinations: [
        { handle: 'portfolio', destination },
        { handle: 'portfolio-again', destination },
      ],
    },
    [],
  );
  fixture.detectChanges();

  const root: HTMLElement = fixture.nativeElement;
  expect(root.querySelector('.publication')).toBeNull();
  expect(root.querySelector('.sharing')).toBeNull();
  expect(reviewSharing).toHaveBeenCalledTimes(1);
  const click = (scope: ParentNode, label: string) => {
    const button = Array.from(scope.querySelectorAll('button')).find(
      (item) => item.textContent.trim() === label,
    );
    expect(button).toBeDefined();
    button?.click();
    fixture.detectChanges();
  };
  click(root, 'Manage sharing');
  expect(root.querySelector('.review-preview')).toBeNull();
  expect(root.querySelector('.sharing')).not.toBeNull();
  const checkbox = () =>
    Array.from(root.querySelectorAll<HTMLLabelElement>('label'))
      .find((label) => label.textContent.includes('Web page activity'))
      ?.querySelector('input');
  expect(checkbox()?.checked).toBe(false);
  expect(root.textContent).toContain('Selected activity is measured automatically');
  expect(root.textContent).toContain('Placement 1 of 2');
  expect(root.textContent).toContain('Placement 2 of 2');
  checkbox()?.click();
  const pdfLinks = Array.from(root.querySelectorAll('label'))
    .find((label) => label.textContent.includes('Links in hosted and downloaded PDFs'))
    ?.querySelector('input');
  expect(pdfLinks?.matches(':disabled')).toBe(false);
  pdfLinks?.click();
  const mode = root.querySelector<HTMLSelectElement>('.destination select');
  if (!mode) throw new Error('Missing link choice');
  mode.value = 'Unmeasured';
  mode.dispatchEvent(new Event('change'));
  fixture.detectChanges();
  click(root, 'Create web link');
  expect(reviewSharing).toHaveBeenLastCalledWith(
    'workspace',
    draft,
    'create-share',
    undefined,
    expect.objectContaining({
      measurement: 'WebActivity, PdfLinkRequests',
      links: [{ slot: 'portfolio', mode: 'Unmeasured' }],
    }),
  );
  expect(checkbox()?.checked).toBe(false);
  expect(mode.value).toBe('Direct');

  click(root, 'Create another web link');
  const request = reviewSharing.mock.lastCall?.[4];
  expect(request).not.toHaveProperty('measurement');
  expect(request).not.toHaveProperty('links');
  const [second, first] = Array.from(root.querySelectorAll('.delivery'));
  const staging = new Subject<void>();
  reviewSharing.mockReturnValueOnce(staging);
  expect(first.querySelector<HTMLElement>('.copy-options')?.hidden).toBe(true);
  click(first, 'More');
  expect(first.querySelector<HTMLElement>('.copy-options')?.hidden).toBe(false);
  expect(second.querySelector<HTMLElement>('.copy-options')?.hidden).toBe(true);
  click(first, 'Withdraw link');
  expect(first.textContent).toContain('Confirm withdrawal');
  expect(second.textContent).not.toContain('Confirm withdrawal');
  click(first, 'Cancel');
  expect(first.textContent).not.toContain('Confirm withdrawal');
  click(first, 'Prepare hosted PDF');
  expect(first.textContent).toContain('Preparing hosted PDF...');
  expect(second.textContent).toContain('Prepare hosted PDF');
  staging.error(new Error('Rendering failed'));
  fixture.detectChanges();
  expect(first.textContent).toContain('Prepare hosted PDF');
  expect(root.textContent).toContain('Could not prepare the PDF');
  click(first, 'Delivery settings');
  expect(first.textContent).toContain('Measurement requested');
  expect(first.textContent).toContain('Load the engagement report');
  expect(first.textContent).toContain(destination);
  click(first, 'Turn off measurement');
  expect(first.textContent).toContain('Measurement turned off');
  expect(first.textContent).toContain('To measure future activity, create a new link');
  expect(first.querySelector('a[href^="/r/"]')).not.toBeNull();
  click(first, 'Disable link');
  expect(first.textContent).toContain('Disabled');
  expect(second.textContent).not.toContain('Measurement turned off');
  expect(deliveryControls).toHaveBeenNthCalledWith(
    3,
    'workspace',
    copyIds[0],
    'disable-measurement',
  );
  expect(deliveryControls).toHaveBeenNthCalledWith(
    4,
    'workspace',
    copyIds[0],
    'disable-link',
    occurrence,
  );
  click(root, 'Back to review');
  measurementPolicy.mockReturnValue(of({ available: false, automatic: false }));
  click(root, 'Manage sharing');
  expect(root.querySelector('details')?.open).toBe(true);
  expect(root.textContent).toContain('Measurement is disabled on this server');
  expect(checkbox()?.matches(':disabled')).toBe(true);
});
