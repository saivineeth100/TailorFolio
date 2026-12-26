import { Component, inject, InjectionToken } from '@angular/core';
import { CatalogBlock, ResumePage, type ResolvedCatalogBlock } from 'resume-components';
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
}

export const CORPUS = new InjectionToken<CorpusInput>('Component check input');

@Component({
  imports: [ResumePage, CatalogBlock],
  selector: 'app-root',
  styleUrl: './component-corpus.scss',
  templateUrl: './component-corpus.html',
})
export class ComponentCorpus {
  protected readonly fixture = inject(CORPUS);
  protected readonly page = project(master(this.fixture.entries, 1));
  protected readonly blocks = compose(this.fixture);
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
