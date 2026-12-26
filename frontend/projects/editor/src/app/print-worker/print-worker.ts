import { Component, inject, InjectionToken } from '@angular/core';
import { DocumentPreview, type ResumeDocument } from 'resume-components';

export const APPROVED_DOCUMENT = new InjectionToken<ResumeDocument>('approved print document');

@Component({
  imports: [DocumentPreview],
  selector: 'app-root',
  styleUrl: './print-worker.scss',
  templateUrl: './print-worker.html',
})
export class PrintWorker {
  protected readonly document = inject(APPROVED_DOCUMENT);
}
