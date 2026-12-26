import { bootstrapApplication } from '@angular/platform-browser';
import { CORPUS, ComponentCorpus, type CorpusInput } from './component-corpus';

async function boot() {
  const response = await fetch('/component-corpus.json');
  if (!response.ok) throw new Error('Component check input unavailable');
  const fixture: CorpusInput = await response.json();
  await bootstrapApplication(ComponentCorpus, {
    providers: [{ provide: CORPUS, useValue: fixture }],
  });
}

void boot();
