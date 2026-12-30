import { HttpClient } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { DocumentPreview, isResumeDocument, type ResumeDocument } from 'resume-components';

interface PublishedResume {
  readonly formatVersion: number;
  readonly document: unknown;
}

@Component({
  selector: 'app-published-resume',
  imports: [DocumentPreview, RouterLink],
  templateUrl: './homepage.html',
  styleUrl: './homepage.scss',
})
export class Homepage {
  // Choose once so a resize or rotation never overrides the reader's choice.
  protected readonly reading = signal(window.matchMedia?.('(max-width: 40rem)').matches ?? false);
  protected readonly resume = signal<ResumeDocument | null>(null);
  protected readonly status = signal('Loading resume...');
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);

  constructor() {
    this.load();
  }

  protected load() {
    this.status.set('Loading resume...');
    this.http
      .get<PublishedResume>('/v1/public/resume')
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (bundle) => {
          if (bundle?.formatVersion === 1 && isResumeDocument(bundle.document)) {
            this.resume.set(bundle.document);
          } else {
            this.status.set('Could not load the published resume.');
          }
        },
        error: (error) => {
          this.status.set(
            error.status === 404
              ? 'No resume has been published.'
              : 'Could not load the published resume.',
          );
        },
      });
  }
}
