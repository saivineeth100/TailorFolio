import { Component, computed, input } from '@angular/core';
import { CatalogBlock } from '../catalog/catalog-block/catalog-block';
import { RecordBlock } from '../records/record-block/record-block';
import { presentRecord, type RecordSection } from '../records/present-record';

export interface ResumeContent {
  readonly name: string;
  readonly email: string;
  readonly sections: readonly { readonly heading: string; readonly text: string }[];
  readonly recordSections?: readonly RecordSection[];
}

@Component({
  selector: 'tf-resume-page',
  imports: [CatalogBlock, RecordBlock],
  styleUrl: './resume-page.scss',
  templateUrl: './resume-page.html',
})
export class ResumePage {
  readonly page = input.required<ResumeContent>();

  protected readonly populatedRecords = computed(() =>
    (this.page().recordSections ?? []).flatMap(({ heading, records }) => {
      const visible = records.map(presentRecord).filter((record) => record !== undefined);
      return visible.length ? [{ heading, records: visible }] : [];
    }),
  );
}
