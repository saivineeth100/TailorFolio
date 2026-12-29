import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { DocumentPreview, isResumeDocument, type ResumeDocument } from 'resume-components';
import { catchError, map, of, startWith, Subject, switchMap } from 'rxjs';
import { hostedBundlePath, hostedReference } from '../hosted-reference';
import { MeasurementChoice } from '../measurement-choice/measurement-choice';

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
        }
        this.resume.set(document);
        this.status.set(status);
      });
  }

  protected visibility() {
    if (!document.hidden) this.retry();
  }

  protected retry() {
    this.refresh.next();
  }
}
