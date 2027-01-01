import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router } from '@angular/router';
import { DatePipe, Location } from '@angular/common';
import {
  afterRenderEffect,
  type ElementRef,
  untracked,
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  input,
  type OnInit,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { EngagementDashboard } from './engagement-dashboard/engagement-dashboard';
import { studioApi } from '../draft-design/studio-api';
import { Account } from 'core';
import { nameFor, previewDiagnostic } from 'design-studio';
import { object } from '../profile-forms/storage';
import { DocumentPreview, isResumeDocument, type ResumeDocument } from 'resume-components';
import { defer, finalize, forkJoin, of, switchMap, tap, type Observable } from 'rxjs';
import {
  linkMode,
  measurementGuidance,
  measurementOptions,
  reviewApi,
  revisionNameLimit,
  type DeliveryLink,
  type LinkMode,
  type MeasurementSignal,
  type MeasurementState,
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
  imports: [DatePipe, DocumentPreview, EngagementDashboard],
  templateUrl: './review-sharing.html',
  styleUrls: ['./review-sharing.scss', './sharing.scss', './link-options.scss'],
})
export class ReviewSharing implements OnInit {
  readonly workspace = input.required<string>();
  readonly draft = input.required<string>();
  readonly draftVersion = input.required<number>();
  readonly savedReference = input<Review['reference']>();
  readonly initialRevision = input<Revision>();
  readonly startSharing = input(false);
  protected readonly managing = signal(false);
  protected readonly expanded = signal<string | null>(null);
  protected readonly confirmWithdraw = signal<string | null>(null);
  private readonly sharingHeading = viewChild<ElementRef<HTMLElement>>('sharingHeading');
  private focusPage = false;

  protected showSharing(open: boolean) {
    this.focusPage = true;
    this.message.set('');
    this.confirmWithdraw.set(null);
    this.managing.set(open);
  }

  protected toggleActions(id: string) {
    this.expanded.update((current) => (current === id ? null : id));
    this.confirmWithdraw.set(null);
  }

  readonly inspectDraft = input(false);
  protected readonly draftCover = signal<ResumeDocument | null>(null);
  readonly blocked = input(false);
  readonly activeView = input(true);
  readonly onePageGoal = input(false);
  readonly itemNames = input<Readonly<Record<string, string>>>({});
  readonly layoutSaved = output<number>();
  readonly busyChange = output<boolean>();

  private readonly router = inject(Router);
  private readonly location = inject(Location);
  private readonly params = toSignal(inject(ActivatedRoute).queryParamMap, { requireSync: true });
  private readonly panel = viewChild<ElementRef<HTMLElement>>('reportPanel');
  private readonly heading = viewChild<ElementRef<HTMLElement>>('reviewHeading');
  private readonly dashboard = viewChild(EngagementDashboard);
  private returningFromReport = false;
  private openedHere = false;
  protected readonly report = computed(() => {
    const revision = this.selected() ?? this.initialRevision();
    const query = this.params();
    return this.activeView() &&
      this.canShare() &&
      revision &&
      query.get('view') === 'engagement' &&
      query.get('workspace') === this.workspace() &&
      query.get('draft') === this.draft() &&
      query.get('revision') === revision.id
      ? revision
      : null;
  });

  protected openReport() {
    const revision = this.selected();
    if (!revision || !this.canShare()) return;
    this.openedHere = true;
    void this.router.navigate(['/admin/editor'], {
      queryParams: {
        view: 'engagement',
        workspace: this.workspace(),
        draft: this.draft(),
        revision: revision.id,
        number: revision.number,
      },
    });
  }

  closeReport() {
    if (!this.report()) return false;
    this.backToSharing();
    return true;
  }

  protected backToSharing() {
    if (this.openedHere) this.location.back();
    else
      void this.router.navigate(['/admin/editor'], {
        queryParams: { workspace: this.workspace() },
        replaceUrl: true,
      });
  }

  private readonly rendered = viewChild(DocumentPreview);
  private readonly account = inject(Account);
  protected readonly canEdit = computed(() => this.account.canEdit(this.draft()));
  protected readonly canShare = computed(() => this.account.canShare(this.draft()));
  protected readonly canApprove = computed(() => this.account.canApprove(this.draft()));
  private readonly destroy = inject(DestroyRef);
  private readonly api = computed(() => reviewApi(this.account, this.workspace(), this.draft()));
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly paper = signal<Paper>(0);
  private readonly review = signal<Review | null>(null);
  protected readonly history = signal<readonly Revision[]>([]);
  protected readonly loadingHistory = signal(false);
  protected readonly historyError = signal(false);
  protected readonly moreHistory = signal(false);
  private readonly selection = signal<{
    readonly revision: Revision;
    readonly document: ResumeDocument | null;
    readonly draftVersionAtSelection: number;
  } | null>(null);
  protected readonly selected = computed(() => this.selection()?.revision ?? null);
  protected readonly frozen = computed(() => this.selection()?.document ?? null);
  protected readonly nextShare = signal<string | undefined>(undefined);
  protected readonly shares = signal<readonly Share[]>([]);
  protected readonly hasWebLink = (share: Share) => share.sharePath !== '';
  protected readonly days = signal(7);
  protected readonly allowPdfDownload = signal(false);
  protected readonly policy = signal<'loading' | 'unavailable' | 'error' | 'automatic' | 'opt-in'>(
    'loading',
  );
  protected readonly pdfLinksAvailable = signal(false);
  protected readonly policyAvailable = computed(
    () => this.policy() === 'automatic' || this.policy() === 'opt-in',
  );
  protected readonly measurementGuidance = measurementGuidance;
  protected readonly measurementOptions = measurementOptions;
  protected readonly measurement = signal<readonly MeasurementSignal[]>([]);
  protected readonly linkChoices = signal<ReadonlyMap<string, LinkMode>>(new Map());
  protected readonly delivery = signal<{
    readonly share: string;
    readonly measurement: MeasurementState;
    readonly links: readonly DeliveryLink[];
  } | null>(null);
  protected readonly measurementLabel: Readonly<Record<MeasurementState['status'], string>> = {
    Off: 'Measurement off',
    PolicyUnavailable: 'Measurement unavailable for this link',
    Disabled: 'Measurement turned off',
    Inactive: 'Measurement closed',
    Requested: 'Measurement requested',
  };
  protected readonly linkLabel: Readonly<Record<LinkMode, string>> = {
    Direct: 'Direct',
    Unmeasured: 'Unmeasured redirect',
    Disabled: 'Disabled',
  };
  protected readonly duplicatePlacements = computed(() => {
    const groups = new Map<string, string[]>();
    for (const { handle, destination } of this.frozen()?.destinations ?? []) {
      const group = groups.get(destination);
      if (group) group.push(handle);
      else groups.set(destination, [handle]);
    }
    const labels = new Map<string, string>();
    for (const handles of groups.values()) {
      if (handles.length < 2) continue;
      handles.forEach((handle, index) =>
        labels.set(handle, 'Placement ' + (index + 1) + ' of ' + handles.length),
      );
    }
    return labels;
  });
  protected readonly revisionNameLimit = revisionNameLimit;
  protected readonly newRevisionName = signal('');
  protected readonly renaming = signal(false);
  protected readonly pendingFreeze = signal<FreezeRequest | null>(null);
  protected readonly preparingPdf = signal<string | null>(null);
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
  protected readonly currentReview = computed(() => {
    const review = this.review();
    return review?.reference.draftVersion === this.draftVersion() ? review : null;
  });
  protected readonly preview = computed(
    () => this.frozen() ?? this.currentReview()?.recipient?.document ?? this.draftCover(),
  );
  protected readonly canFreeze = computed(() => {
    return (
      !!this.currentReview()?.approval &&
      !this.loadingHistory() &&
      !this.blocked() &&
      (this.rendered()?.measuredPages() ?? 0) > 0
    );
  });

  protected readonly admin = computed(() => {
    const session = this.account.session();
    return (
      this.account.activeSpace()?.canPublish ??
      (session.page === 'editor' && session.roles.includes('Admin'))
    );
  });
  protected readonly checkingHomepage = signal(false);
  protected readonly homepage = signal<Homepage | null>(null);
  protected readonly confirming = signal<string | null>(null);
  protected refreshHomepage() {
    if (!this.admin() || this.checkingHomepage()) return;
    this.checkingHomepage.set(true);
    this.confirming.set(null);
    this.api()
      .homepage()
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => this.checkingHomepage.set(false)),
      )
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

  constructor() {
    effect((cleanup) => {
      if (!this.managing() || !this.canShare()) return;
      this.policy.set('loading');
      this.pdfLinksAvailable.set(false);
      const subscription = untracked(() =>
        this.account.measurementPolicy().subscribe({
          next: (value) => {
            if (
              !object(value) ||
              typeof value['available'] !== 'boolean' ||
              typeof value['automatic'] !== 'boolean'
            ) {
              this.policy.set('error');
              return;
            }
            this.pdfLinksAvailable.set(
              value['available'] && value['automatic'] && value['pdfLinks'] === true,
            );
            this.policy.set(
              !value['available'] ? 'unavailable' : value['automatic'] ? 'automatic' : 'opt-in',
            );
          },
          error: () => this.policy.set('error'),
        }),
      );
      cleanup(() => subscription.unsubscribe());
    });
    afterRenderEffect(() => {
      const dashboard = this.dashboard();
      if (dashboard) {
        this.returningFromReport = true;
        this.panel()?.nativeElement.focus({ preventScroll: true });
        const dialog = this.panel()?.nativeElement.closest('dialog');
        if (dialog) dialog.scrollTo(0, 0);
        else window.scrollTo(0, 0);
        untracked(() => dashboard.refresh());
      } else {
        const target = this.sharingHeading() ?? this.heading();
        if (!target || !(this.returningFromReport || this.focusPage)) return;
        this.returningFromReport = false;
        this.focusPage = false;
        const heading = target.nativeElement;
        heading.focus({ preventScroll: true });
        const dialog = heading.closest('dialog');
        if (dialog) dialog.scrollTo(0, 0);
        else heading.closest('app-review-sharing')?.scrollIntoView?.({ block: 'start' });
      }
    });
    effect(() => {
      if (!this.activeView()) return;
      // An older revision can be opened deliberately. Only a save after that
      // selection should switch the preview back to the draft.
      const previousVersion =
        this.selection()?.draftVersionAtSelection ?? this.review()?.reference.draftVersion;
      if (previousVersion !== undefined && previousVersion < this.draftVersion()) {
        this.reviewDraft();
      }
    });
  }

  ngOnInit() {
    this.refreshHomepage();
    const revision = this.initialRevision();
    if (revision) {
      this.managing.set(this.startSharing());
      this.history.set([revision]);
      this.openRevision(revision);
      return;
    }

    if (!this.inspectDraft()) this.loadHistory();
    if (!this.activeView()) return;
    const reference = this.savedReference();
    if (
      !this.inspectDraft() &&
      !this.blocked() &&
      reference &&
      reference.draft === this.draft() &&
      reference.draftVersion === this.draftVersion() &&
      reference.version > 0
    ) {
      this.reviewDraft(reference);
      return;
    }

    // Opening the dialog must never persist a default layout or discard local edits.
    this.run(
      this.account.studio(this.workspace(), 'cover', { draft: this.draft() }),
      (data) => {
        if (object(data) && isResumeDocument(data['document']))
          this.draftCover.set(data['document']);
        else this.message.set('No draft preview available.');
      },
      'Could not open this draft.',
    );
  }

  protected loadHistory(before?: number) {
    if (this.loadingHistory()) return;
    this.loadingHistory.set(true);
    this.historyError.set(false);
    this.api()
      .history(before)
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => this.loadingHistory.set(false)),
      )
      .subscribe({
        next: (history) => {
          this.history.set(before ? [...this.history(), ...history] : history);
          this.moreHistory.set(history.length === 50);
        },
        error: () => this.historyError.set(true),
      });
  }

  private prepareLayout() {
    const studio = studioApi(this.account, this.workspace(), this.draft());
    const expectedVersion = this.draftVersion();
    return studio.open().pipe(
      switchMap(({ reference, design }) => {
        if (reference.draftVersion !== expectedVersion) throw new Error('Draft changed');
        if (reference.version > 0) return of(reference);
        if (!this.canEdit()) throw new Error('Editor layout required');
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

  protected reviewDraft(saved?: Review['reference']) {
    if (this.busy() || this.blocked() || this.pendingFreeze() || this.pendingShare()) return;
    if (this.manualDraftVersion !== this.draftVersion()) {
      this.manualDraftVersion = this.draftVersion();
      this.manualFields.set([]);
      this.approvedManual.set([]);
    }
    this.managing.set(false);
    this.confirming.set(null);
    this.draftCover.set(null);
    this.renaming.set(false);
    this.selection.set(null);
    this.nextShare.set(undefined);
    this.shares.set([]);
    this.resetDeliveryChoices();
    this.review.set(null);
    this.run(
      (saved ? of(saved) : this.prepareLayout()).pipe(
        switchMap((reference) => this.api().review(reference, this.paper(), this.approvedManual())),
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
      this.canEdit()
        ? 'Could not review this draft. Save its layout in Design, then try again.'
        : 'An editor must save the layout before approval. Reopen the draft after it is saved.',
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
        name: this.newRevisionName().trim() || undefined,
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
            this.newRevisionName.set('');
            this.history.update((items) => [
              revision,
              ...items.filter((item) => item.id !== revision.id),
            ]);
            this.selectRevision(revision, review?.recipient?.document ?? null, []);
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
      forkJoin({
        document: api.revision(revision.id),
        shares: this.canShare() ? api.shares(revision.id) : of([] as Share[]),
      }),
      (value) => this.selectRevision(revision, value.document, value.shares),
      'Could not open this saved revision.',
    );
  }

  private selectRevision(
    revision: Revision,
    document: ResumeDocument | null,
    shares: readonly Share[],
  ) {
    this.renaming.set(false);
    this.expanded.set(null);
    this.confirmWithdraw.set(null);
    this.draftCover.set(null);
    this.selection.set({ revision, document, draftVersionAtSelection: this.draftVersion() });
    this.review.set(null);
    this.resetDeliveryChoices();
    this.setSharePage(shares, false);
  }

  protected renameRevision(value: string) {
    const selection = this.selection();
    if (!selection || !this.renaming() || this.busy() || this.pendingShare()) return;
    const name = value.trim() || null;
    this.run(
      this.api().rename(selection.revision, name),
      (revision) => {
        this.selection.set({ ...selection, revision });
        this.history.update((items) =>
          items.map((item) => (item.id === revision.id ? revision : item)),
        );
        this.renaming.set(false);
        this.message.set(name ? 'Revision name saved.' : 'Revision name removed.');
      },
      'Could not save the revision name. Try again.',
      (error) => {
        if (error instanceof HttpErrorResponse && error.status === 412)
          this.message.set(
            'Another tab changed the name. Reopen this resume to see the latest name.',
          );
      },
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

  private resetDeliveryChoices() {
    this.measurement.set([]);
    this.linkChoices.set(new Map());
    this.delivery.set(null);
  }

  protected setMeasurement(signal: MeasurementSignal, selected: boolean) {
    this.measurement.update((signals) =>
      selected
        ? [...signals.filter((item) => item !== signal), signal]
        : signals.filter((item) => item !== signal),
    );
  }

  protected setLinkChoice(slot: string, mode: string) {
    if (!linkMode(mode)) return;
    this.linkChoices.update((choices) => {
      const next = new Map(choices);
      if (mode === 'Direct') next.delete(slot);
      else next.set(slot, mode);
      return next;
    });
  }

  protected webDestination(destination: string) {
    return /^https?:\/\//i.test(destination);
  }

  protected toggleDelivery(share: Share) {
    if (this.delivery()?.share === share.id) this.delivery.set(null);
    else this.openDelivery(share);
  }

  protected selectedSignals(state: MeasurementState) {
    const requested = state.requested.split(', ');
    return measurementOptions
      .filter(({ value }) => state.requested === 'All' || requested.includes(value))
      .map(({ label }) => label)
      .join(', ');
  }

  protected openDelivery(share: Share) {
    const api = this.api();
    this.run(
      forkJoin({ measurement: api.measurement(share.id), links: api.links(share.id) }),
      (details) => this.delivery.set({ share: share.id, ...details }),
      'Could not load these delivery settings. Try again.',
    );
  }

  protected disableMeasurement(share: Share) {
    const details = this.delivery();
    if (details?.share !== share.id || this.pendingShare()) return;
    this.run(
      this.api().disableMeasurement(share.id),
      (measurement) => {
        this.delivery.set({ ...details, measurement });
        this.message.set('Measurement is off. This share stays accessible.');
      },
      'Could not confirm measurement was turned off. Check the delivery settings before retrying.',
    );
  }

  protected disableLink(share: Share, link: DeliveryLink) {
    const details = this.delivery();
    if (
      details?.share !== share.id ||
      this.pendingShare() ||
      link.mode !== 'Unmeasured' ||
      link.disabled
    )
      return;
    const api = this.api();
    this.run(
      api.disableLink(share.id, link.occurrence).pipe(switchMap(() => api.links(share.id))),
      (links) => {
        this.delivery.set({ ...details, links });
        this.message.set('Link disabled for this copy.');
      },
      'Could not confirm the link was disabled. Refresh the delivery settings.',
    );
  }

  protected createShare(privateExport: boolean) {
    const revision = this.selected();
    if (!revision || this.busy()) return;
    const measurement = (this.policyAvailable() ? this.measurement() : []).filter(
      (signal) =>
        (signal !== 'DownloadRequests' || this.allowPdfDownload()) &&
        (signal !== 'PdfLinkRequests' || this.pdfLinksAvailable()),
    );
    const links = [...this.linkChoices()].map(([slot, mode]) => ({ slot, mode }));
    const request: ShareRequest = this.pendingShare() ?? {
      requestId: crypto.randomUUID(),
      revision: revision.id,
      expiresAt: new Date(Date.now() + this.days() * dayMilliseconds).toISOString(),
      privateExport,
      allowPdfDownload: !privateExport && this.allowPdfDownload(),
      ...(!privateExport && measurement.length ? { measurement: measurement.join(', ') } : {}),
      ...(!privateExport && links.length ? { links } : {}),
    };
    this.pendingShare.set(request);
    const api = this.api();
    this.run(
      api.create(request).pipe(
        tap((share) => {
          this.pendingShare.set(null);
          this.remember(share);
          if (!request.privateExport) this.resetDeliveryChoices();
        }),
        switchMap((share) =>
          request.privateExport && !share.pdfReady ? this.preparePdf(share) : of(null),
        ),
      ),
      () => {
        this.message.set(
          request.privateExport
            ? 'Clean PDF ready to download.'
            : 'Web link created for revision ' + revision.number + '.',
        );
      },
      request.privateExport
        ? 'Could not prepare the clean PDF. Retry the pending step.'
        : 'Could not confirm the web link. Retry to recover the same link.',
      (error) => {
        if (error instanceof HttpErrorResponse && [404, 409, 422].includes(error.status)) {
          this.pendingShare.set(null);
        }
      },
    );
  }

  private preparePdf(share: Share) {
    return defer(() => {
      this.preparingPdf.set(share.id);
      return this.api().render(share.id);
    }).pipe(
      tap(() => this.remember({ ...share, pdfReady: true })),
      finalize(() => this.preparingPdf.set(null)),
    );
  }

  protected render(share: Share) {
    this.run(
      this.preparePdf(share),
      () => {
        this.message.set(share.sharePath ? 'Hosted PDF is ready.' : 'Clean PDF ready to download.');
      },
      'Could not prepare the PDF. Try again.',
    );
  }

  protected withdraw(share: Share) {
    if (this.confirmWithdraw() !== share.id || this.pendingShare()) return;
    this.run(
      this.api().withdraw(share),
      (withdrawn) => {
        this.expanded.set(null);
        this.confirmWithdraw.set(null);
        this.remember(withdrawn);
        if (this.delivery()?.share === withdrawn.id) this.delivery.set(null);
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
