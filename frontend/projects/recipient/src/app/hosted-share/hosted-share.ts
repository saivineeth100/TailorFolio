import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { DocumentPreview, isResumeDocument, type ResumeDocument } from 'resume-components';
import { catchError, map, of, startWith, Subject, switchMap } from 'rxjs';
import { hostedBundlePath, hostedReference } from '../hosted-reference';

@Component({
  selector: 'app-hosted-share',
  imports: [DocumentPreview],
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

  constructor() {
    this.route.paramMap
      .pipe(
        switchMap((params) =>
          this.refresh.pipe(
            startWith(undefined),
            switchMap(() => {
              const reference = params.get('reference');
              this.resume.set(null);
              this.status.set('Loading shared resume...');
              if (!hostedReference(reference))
                return of({ document: null, status: 'This share is unavailable.' });
              return this.http
                .get<{ formatVersion?: unknown; document?: unknown }>(hostedBundlePath(reference))
                .pipe(
                  map((bundle) =>
                    bundle?.formatVersion === 1 && isResumeDocument(bundle.document)
                      ? { document: bundle.document, status: '' }
                      : { document: null, status: 'Could not load the shared resume.' },
                  ),
                  catchError((error: unknown) =>
                    of({
                      document: null,
                      status:
                        error instanceof HttpErrorResponse && error.status === 404
                          ? 'This share is unavailable.'
                          : 'Could not load the shared resume.',
                    }),
                  ),
                );
            }),
          ),
        ),
        takeUntilDestroyed(this.destroy),
      )
      .subscribe(({ document, status }) => {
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
