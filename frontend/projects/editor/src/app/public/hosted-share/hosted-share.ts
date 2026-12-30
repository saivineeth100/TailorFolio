import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { DocumentPreview, isResumeDocument, type ResumeDocument } from 'resume-components';
import { catchError, map, of, startWith, Subject, switchMap } from 'rxjs';
import { hostedBundlePath, hostedReference } from '../hosted-reference';
import {
  MeasurementChoice,
  type MeasurementConsent,
} from '../measurement-choice/measurement-choice';

const unavailable = 'This share is unavailable.';

@Component({
  selector: 'app-hosted-share',
  imports: [DocumentPreview, MeasurementChoice],
  host: { '(document:visibilitychange)': 'visibility()' },
  templateUrl: './hosted-share.html',
  styleUrl: './hosted-share.scss',
})
export class HostedShare {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly destroy = inject(DestroyRef);
  private readonly refresh = new Subject<void>();
  protected readonly linkConsent = signal<MeasurementConsent | null>(null);
  protected readonly resume = signal<ResumeDocument | null>(null);
  protected readonly status = signal('Loading shared resume...');
  // Keep the decision across tab rechecks, and use the share reference as the view identity.
  protected readonly measurementReferences = signal<string[]>([]);

  constructor() {
    this.route.paramMap
      .pipe(
        switchMap((params) => {
          const reference = params.get('reference');
          this.measurementReferences.set([]);
          this.linkConsent.set(null);
          return this.refresh.pipe(
            startWith(undefined),
            switchMap(() => {
              this.resume.set(null);
              this.status.set('Loading shared resume...');
              if (!hostedReference(reference))
                return of({ reference, document: null, status: unavailable });
              return this.http
                .get<{ formatVersion?: unknown; document?: unknown }>(hostedBundlePath(reference))
                .pipe(
                  map((bundle) =>
                    bundle?.formatVersion === 1 && isResumeDocument(bundle.document)
                      ? { reference, document: bundle.document, status: '' }
                      : { reference, document: null, status: 'Could not load the shared resume.' },
                  ),
                  catchError((error: unknown) =>
                    of({
                      reference,
                      document: null,
                      status:
                        error instanceof HttpErrorResponse && error.status === 404
                          ? unavailable
                          : 'Could not load the shared resume.',
                    }),
                  ),
                );
            }),
          );
        }),
        takeUntilDestroyed(this.destroy),
      )
      .subscribe(({ reference, document, status }) => {
        if (document && reference && this.measurementReferences().length === 0) {
          this.measurementReferences.set([reference]);
        } else if (status === unavailable) {
          this.measurementReferences.set([]);
          this.linkConsent.set(null);
        }
        this.resume.set(document);
        this.status.set(status);
      });
  }

  protected reportLink(event: MouseEvent) {
    if (!event.isTrusted || event.defaultPrevented || (event.button !== 0 && event.button !== 1))
      return;
    const consent = this.linkConsent();
    const reference = this.measurementReferences()[0];
    if (!consent || !reference || Date.now() >= consent.expiresAt || !this.resume()) return;
    const link =
      event.target instanceof Element ? event.target.closest('a[data-resume-link]') : null;
    if (
      !(link instanceof HTMLAnchorElement) ||
      (link.protocol !== 'https:' && link.protocol !== 'http:')
    )
      return;
    // Opaque redirects in the approved bundle are explicitly unmeasured.
    if (link.origin === location.origin && /^\/l\/[a-f0-9]{64}$/.test(link.pathname)) return;
    const slot = link.dataset['resumeLink'];
    const intent = globalThis.crypto?.randomUUID?.();
    if (!slot || !intent) return;

    // Keep the original link's browser behavior even if reporting fails or navigation starts.
    void fetch(hostedBundlePath(reference) + '/measurement/link-request', {
      method: 'POST',
      credentials: 'omit',
      referrerPolicy: 'no-referrer',
      keepalive: true,
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ proof: consent.proof, slot, intent }),
    }).catch(() => {});
  }

  protected visibility() {
    if (!document.hidden) this.retry();
  }

  protected retry() {
    this.refresh.next();
  }
}
