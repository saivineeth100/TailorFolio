import { bootstrapApplication } from '@angular/platform-browser';
import type { ResumeDocument } from 'resume-components';
import { APPROVED_DOCUMENT, PrintWorker } from './print-worker';

async function boot() {
  const response = await fetch('/approved-document.json');
  if (!response.ok) throw new Error('Approved document unavailable.');
  const document: ResumeDocument = await response.json();
  await bootstrapApplication(PrintWorker, {
    providers: [{ provide: APPROVED_DOCUMENT, useValue: document }],
  });
}

void boot();
