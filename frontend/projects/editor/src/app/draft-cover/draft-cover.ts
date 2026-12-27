import { Component, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Account } from 'core';
import { DocumentPreview, type ResumeDocument } from 'resume-components';
import { map } from 'rxjs';
import { document } from '../draft-design/studio-api';
import type { DraftReference } from '../fork-editor/draft-api';
import { object } from '../profile-forms/storage';

@Component({
  selector: 'app-draft-cover',
  imports: [DocumentPreview],
  templateUrl: './draft-cover.html',
  styleUrl: './draft-cover.scss',
})
export class DraftCover {
  readonly workspace = input.required<string>();
  readonly draft = input.required<DraftReference>();
  private readonly account = inject(Account);

  protected readonly cover = rxResource({
    params: () => ({ workspace: this.workspace(), draft: this.draft() }),
    stream: ({ params: { workspace, draft } }) =>
      this.account.studio(workspace, 'cover', { draft: draft.id }).pipe(
        map((value): { layout: string | null; page: ResumeDocument | null } => {
          if (
            !object(value) ||
            typeof value['version'] !== 'number' ||
            !Number.isSafeInteger(value['version']) ||
            value['version'] < draft.version ||
            !(value['layout'] === null || typeof value['layout'] === 'string') ||
            !(value['document'] === null || document(value['document']))
          ) {
            throw new Error('Unexpected resume preview');
          }
          const page = value['document'];
          return { layout: value['layout'], page: page?.root.children.length ? page : null };
        }),
      ),
  });
}
