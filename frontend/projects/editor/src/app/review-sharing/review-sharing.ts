import { HttpErrorResponse } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import {
  Component,
  computed,
  DestroyRef,
  inject,
  input,
  type OnInit,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { studioApi } from '../draft-design/studio-api';
import { Account } from 'core';
import { nameFor, previewDiagnostic } from 'design-studio';
import { DocumentPreview, type ResumeDocument } from 'resume-components';
import { finalize, forkJoin, of, switchMap, tap, type Observable } from 'rxjs';
import {
  reviewApi,
  type Homepage,
  type FreezeRequest,
  type ManualApproval,
  type Paper,
  type Review,
  type Revision,
  type Share,
  type ShareRequest,
} from './review-api';

const dayMilliseconds = 24 * 60 * 60 * 1000;

@Component({
  selector: 'app-review-sharing',
  imports: [DatePipe, DocumentPreview],
  templateUrl: './review-sharing.html',
  styleUrl: './review-sharing.scss',
})
export class ReviewSharing implements OnInit {
  readonly workspace = input.required<string>();
  readonly draft = input.required<string>();
  readonly draftVersion = input.required<number>();
  readonly blocked = input(false);
  readonly activeView = input(true);
  readonly onePageGoal = input(false);
  readonly itemNames = input<Readonly<Record<string, string>>>({});
  readonly layoutSaved = output<number>();
  readonly busyChange = output<boolean>();

  private readonly rendered = viewChild(DocumentPreview);
  private readonly account = inject(Account);
  private readonly destroy = inject(DestroyRef);
  private readonly api = computed(() => reviewApi(this.account, this.workspace(), this.draft()));
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly paper = signal<Paper>(0);
  protected readonly review = signal<Review | null>(null);
  protected readonly history = signal<readonly Revision[]>([]);
  protected readonly moreHistory = signal(false);
  protected readonly selected = signal<Revision | null>(null);
  protected readonly frozen = signal<ResumeDocument | null>(null);
  protected readonly nextShare = signal<string | undefined>(undefined);
  protected readonly shares = signal<readonly Share[]>([]);
  protected readonly days = signal(7);
  protected readonly allowPdfDownload = signal(false);
  protected readonly pendingFreeze = signal<FreezeRequest | null>(null);
  protected readonly pendingShare = signal<ShareRequest | null>(null);
  protected readonly canShareWithDevice = typeof navigator.share === 'function';
  protected readonly diagnostic = previewDiagnostic;
  protected readonly fieldName = nameFor;
  protected readonly manualFields = signal<readonly ManualApproval[]>([]);
  protected readonly approvedManual = signal<readonly ManualApproval[]>([]);
  private manualDraftVersion?: number;
  protected readonly frozenPaper = computed(() => {
    const paper = this.frozen()?.page['Paper'];
    return paper?.$type === 'paper' && paper.size === 1 ? 'US Letter' : 'A4';
  });
  protected readonly preview = computed(() => this.frozen() ?? this.review()?.recipient?.document);
  protected readonly canFreeze = computed(() => {
    const review = this.review();
    return (
      !!review?.approval &&
      review.reference.draftVersion === this.draftVersion() &&
      !this.blocked() &&
      (this.rendered()?.measuredPages() ?? 0) > 0
    );
  });

  protected readonly admin = computed(() => {
    const session = this.account.session();
    return session.page === 'editor' && session.roles.includes('Admin');
  });
  protected readonly homepage = signal<Homepage | null>(null);
  protected readonly confirming = signal<string | null>(null);
  protected refreshHomepage() {
    if (!this.admin()) return;
    this.confirming.set(null);
    this.api()
      .homepage()
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (state) => this.homepage.set(state),
        error: () => this.homepage.set(null),
      });
  }
  protected publish() {
    const revision = this.selected();
    const state = this.homepage();
    if (
      !this.admin() ||
      !revision ||
      !state ||
      this.confirming() !== revision.id ||
      this.busy() ||
      this.blocked()
    )
      return;
    this.confirming.set(null);
    this.run(
      this.api().publish(revision.id, state.publicationId),
      (updated) => {
        this.homepage.set(updated);
        this.message.set('Revision ' + revision.number + ' is now public on the homepage.');
      },
      'Publication could not be confirmed. Check the current homepage before trying again.',
      () => {
        this.homepage.set(null);
        this.refreshHomepage();
      },
    );
  }

  ngOnInit() {
    this.refreshHomepage();
    this.loadHistory();
  }

  protected loadHistory(before?: number) {
    this.run(
      this.api().history(before),
      (history) => {
        this.history.set(before ? [...this.history(), ...history] : history);
        this.moreHistory.set(history.length === 50);
      },
      'Could not load revision history.',
    );
  }

  private prepareLayout() {
    const studio = studioApi(this.account, this.workspace(), this.draft());
    const expectedVersion = this.draftVersion();
    return studio.open().pipe(
      switchMap(({ reference, design }) => {
        if (reference.draftVersion !== expectedVersion) throw new Error('Draft changed');
        if (reference.version > 0) return of(reference);
        if (design.unplaced.length) throw new Error('Placement required');
        return studio.writeDesign({ design, expectedVersion, requestId: crypto.randomUUID() }).pipe(
          tap((saved) => {
            if (
              saved.draft !== this.draft() ||
              saved.draftVersion !== expectedVersion + 1 ||
              saved.version !== 1
            )
              throw new Error('Unexpected layout version');
            this.manualDraftVersion = saved.draftVersion;
            this.layoutSaved.emit(saved.draftVersion);
          }),
        );
      }),
    );
  }

  protected reviewDraft() {
    if (this.busy() || this.blocked() || this.pendingFreeze() || this.pendingShare()) return;
    if (this.manualDraftVersion !== this.draftVersion()) {
      this.manualDraftVersion = this.draftVersion();
      this.manualFields.set([]);
      this.approvedManual.set([]);
    }
    this.confirming.set(null);
    this.selected.set(null);
    this.frozen.set(null);
    this.nextShare.set(undefined);
    this.shares.set([]);
    this.review.set(null);
    this.run(
      this.prepareLayout().pipe(
        switchMap(() => this.api().review(this.paper(), this.approvedManual())),
      ),
      (review) => {
        this.review.set(review);
        const fields = new Map(this.manualFields().map((field) => [this.manualKey(field), field]));
        for (const issue of review.diagnostics) {
          if (issue.code !== 'RECIPIENT_APPROVAL_REQUIRED' || !issue.field) continue;
          const field = { item: issue.field.item.value, field: issue.field.key.value };
          fields.set(this.manualKey(field), field);
        }
        this.manualFields.set([...fields.values()]);
        if (review.error) this.message.set(previewDiagnostic(review.error));
      },
      'Could not review this draft. Save its layout in Design, then try again.',
    );
  }

  protected manualKey(field: ManualApproval) {
    return field.item + ':' + field.field;
  }

  protected isApproved(field: ManualApproval) {
    return this.approvedManual().some((item) => this.manualKey(item) === this.manualKey(field));
  }

  protected approveManual(field: ManualApproval, approved: boolean) {
    this.approvedManual.update((fields) =>
      approved
        ? [...fields, field]
        : fields.filter((item) => this.manualKey(item) !== this.manualKey(field)),
    );
    this.reviewDraft();
  }

  protected setPaper(value: string) {
    this.paper.set(value === '1' ? 1 : 0);
    this.reviewDraft();
  }

  protected freeze() {
    if (this.busy() || this.blocked()) return;
    const review = this.review();
    const pending = this.pendingFreeze();
    let request: FreezeRequest;
    if (pending) request = pending;
    else {
      if (!review?.approval || !this.canFreeze()) return;
      request = {
        requestId: crypto.randomUUID(),
        expectedDraftVersion: review.reference.draftVersion,
        expectedDesignVersion: review.reference.version,
        approval: review.approval,
        paper: this.paper(),
        approvedManual: this.approvedManual(),
      };
    }
    this.pendingFreeze.set(request);
    this.run(
      this.api()
        .freeze(request)
        .pipe(
          tap((revision) => {
            this.pendingFreeze.set(null);
            this.history.update((items) => [
              revision,
              ...items.filter((item) => item.id !== revision.id),
            ]);
            this.selected.set(revision);
            this.frozen.set(review?.recipient?.document ?? null);
            this.review.set(null);
            this.nextShare.set(undefined);
            this.shares.set([]);
            this.message.set('Revision ' + revision.number + ' saved.');
          }),
        ),
      () => undefined,
      'Could not confirm the revision. Retry to recover the same revision.',
      (error) => {
        if (error instanceof HttpErrorResponse && [404, 409, 412, 422].includes(error.status)) {
          this.pendingFreeze.set(null);
          this.review.set(null);
          this.message.set('The review is no longer current. Review the saved draft again.');
        }
      },
    );
  }

  protected openRevision(revision: Revision) {
    if (this.pendingFreeze() || this.pendingShare()) return;
    this.confirming.set(null);
    const api = this.api();
    this.run(
      forkJoin({ document: api.revision(revision.id), shares: api.shares(revision.id) }),
      (value) => {
        this.selected.set(revision);
        this.review.set(null);
        this.frozen.set(value.document);
        this.setSharePage(value.shares, false);
      },
      'Could not open this saved revision.',
    );
  }

  protected loadMoreShares() {
    const revision = this.selected();
    const cursor = this.nextShare();
    if (!revision || !cursor) return;
    this.run(
      this.api().shares(revision.id, cursor),
      (page) => this.setSharePage(page, true),
      'Could not load more deliveries.',
    );
  }

  private setSharePage(page: readonly Share[], append: boolean) {
    const pageSize = 50;
    this.nextShare.set(page.length === pageSize ? page.at(-1)?.id : undefined);
    const existing = append ? this.shares() : [];
    const known = new Set(existing.map((share) => share.id));
    this.shares.set([...existing, ...page.filter((share) => !known.has(share.id))]);
  }

  protected createShare(privateExport: boolean) {
    const revision = this.selected();
    if (!revision || this.busy()) return;
    const request = this.pendingShare() ?? {
      requestId: crypto.randomUUID(),
      revision: revision.id,
      expiresAt: new Date(Date.now() + this.days() * dayMilliseconds).toISOString(),
      privateExport,
      allowPdfDownload: !privateExport && this.allowPdfDownload(),
    };
    this.pendingShare.set(request);
    const api = this.api();
    this.run(
      api.create(request).pipe(
        tap((share) => {
          this.pendingShare.set(null);
          this.remember(share);
        }),
        switchMap((share) =>
          request.privateExport && !share.pdfReady
            ? api.render(share.id).pipe(tap(() => this.remember({ ...share, pdfReady: true })))
            : of(null),
        ),
      ),
      () => {
        this.message.set(
          privateExport
            ? 'Clean PDF ready to download.'
            : 'Web link created for revision ' + revision.number + '.',
        );
      },
      privateExport
        ? 'Could not prepare the clean PDF. Retry the pending step.'
        : 'Could not confirm the web link. Retry to recover the same link.',
      (error) => {
        if (error instanceof HttpErrorResponse && [404, 409, 422].includes(error.status)) {
          this.pendingShare.set(null);
        }
      },
    );
  }

  protected render(share: Share) {
    this.run(
      this.api().render(share.id),
      () => {
        this.remember({ ...share, pdfReady: true });
        this.message.set(share.sharePath ? 'Hosted PDF is ready.' : 'Clean PDF ready to download.');
      },
      'Could not prepare the PDF. Try again.',
    );
  }

  protected withdraw(share: Share) {
    this.run(
      this.api().withdraw(share),
      (withdrawn) => {
        this.remember(withdrawn);
        this.message.set('Web link withdrawn.');
      },
      'Could not withdraw this web link. Try again.',
    );
  }

  protected active(share: Share) {
    return !share.revokedAt && Date.parse(share.expiresAt) > Date.now();
  }

  protected ownerPdf(share: Share) {
    return this.api().ownerPdf(share.id);
  }

  protected viewerPath(share: Share) {
    return '/viewer/' + share.sharePath.slice('/r/'.length);
  }

  protected async copyLink(path: string) {
    try {
      await navigator.clipboard.writeText(new URL(path, location.origin).href);
      this.message.set('Link copied.');
    } catch {
      this.message.set('Copy the address from the link.');
    }
  }

  protected async shareLink(path: string) {
    try {
      await navigator.share({ url: new URL(path, location.origin).href });
    } catch (error) {
      if (!(error instanceof DOMException && error.name === 'AbortError'))
        this.message.set('Device sharing is unavailable. Use Copy link.');
    }
  }

  private remember(share: Share) {
    this.shares.update((items) => [share, ...items.filter((item) => item.id !== share.id)]);
  }

  private run<T>(
    operation: Observable<T>,
    complete: (result: T) => void,
    message: string,
    failed?: (error: unknown) => void,
  ) {
    if (this.busy()) return;
    this.busy.set(true);
    this.busyChange.emit(true);
    this.message.set('');
    operation
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => {
          this.busy.set(false);
          this.busyChange.emit(false);
        }),
      )
      .subscribe({
        next: complete,
        error: (error: unknown) => {
          this.message.set(message);
          failed?.(error);
        },
      });
  }
}
