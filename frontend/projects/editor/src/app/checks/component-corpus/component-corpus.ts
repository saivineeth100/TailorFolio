import { Component, inject, InjectionToken, signal, viewChild } from '@angular/core';
import {
  CatalogBlock,
  DocumentPreview,
  ResumePage,
  type ResolvedCatalogBlock,
  type ResumeDocument,
} from 'resume-components';
import type { Entry } from '../../profile-forms/records';
import { selectRecord } from '../../record-selection';
import { master, project } from '../../workflow';

type Field = { readonly field: string };
type RecipeBlock = { readonly version: number } & (
  | { readonly id: 'heading' | 'text'; readonly slots: { readonly text: Field } }
  | {
      readonly id: 'link';
      readonly slots: { readonly destination: Field; readonly label?: Field };
    }
);

export interface CorpusInput {
  readonly entries: readonly Entry[];
  readonly recipe: { readonly blocks: readonly RecipeBlock[] };
  readonly accent: string;
  readonly local: string;
  readonly printDocument?: ResumeDocument;
  readonly paginate?: boolean;
}

export const CORPUS = new InjectionToken<CorpusInput>('Component check input');

@Component({
  imports: [ResumePage, CatalogBlock, DocumentPreview],
  selector: 'app-root',
  styleUrl: './component-corpus.scss',
  templateUrl: './component-corpus.html',
})
export class ComponentCorpus {
  protected readonly fixture = inject(CORPUS);
  protected readonly page = project(master(this.fixture.entries, 1));
  protected readonly blocks = compose(this.fixture);
  protected readonly measurement = signal('');
  private readonly printPreview = viewChild(DocumentPreview);

  protected async measure() {
    const preview = this.printPreview();
    if (!preview) throw new Error('Print fixture is missing');
    this.measurement.set(JSON.stringify(await preview.measure()));
  }
}

// The corpus uses a pinned recipe that the engine tests validate from the same fixture.
// The shared catalog renders its leaves from the editor's already-permitted fields.
function compose(input: CorpusInput): ResolvedCatalogBlock[] {
  const entry = input.entries.find(({ kind }) => kind === 'Project');
  if (!entry) return [];
  const { fields } = selectRecord(entry);
  return input.recipe.blocks.flatMap<ResolvedCatalogBlock>((block) => {
    if (block.id === 'link') {
      const destination = fields[block.slots.destination.field];
      if (!destination) return [];
      const label = block.slots.label ? fields[block.slots.label.field] : undefined;
      return [{ id: block.id, version: block.version, destination, label }];
    }
    const text = fields[block.slots.text.field];
    return text ? [{ id: block.id, version: block.version, text }] : [];
  });
}
