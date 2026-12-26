import { Component, input } from '@angular/core';
import { CatalogBlock } from '../catalog/catalog-block/catalog-block';

export interface ResumeContent {
  readonly name: string;
  readonly email: string;
  readonly sections: readonly { readonly heading: string; readonly text: string }[];
}

@Component({
  selector: 'tf-resume-page',
  imports: [CatalogBlock],
  styleUrl: './resume-page.scss',
  templateUrl: './resume-page.html',
})
export class ResumePage {
  readonly page = input.required<ResumeContent>();
}
