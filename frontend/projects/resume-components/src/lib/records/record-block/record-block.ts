import { Component, input } from '@angular/core';
import { CatalogBlock } from '../../catalog/catalog-block/catalog-block';
import type { RecordPresentation } from '../present-record';

@Component({
  imports: [CatalogBlock],
  selector: 'tf-record-block',
  styleUrl: './record-block.scss',
  templateUrl: './record-block.html',
})
export class RecordBlock {
  readonly record = input.required<RecordPresentation>();
}
