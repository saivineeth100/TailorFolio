import { Component, computed, input } from '@angular/core';
import { Heading } from '../../primitives/heading/heading';

/** Values already resolved for the current audience and placement. */
export type ResolvedCatalogBlock = { readonly version: number } & (
  | { readonly id: 'heading' | 'text'; readonly text: string }
  | { readonly id: 'spacer' }
  | { readonly id: 'date-range'; readonly start?: string; readonly end?: string }
  | { readonly id: 'contact-item'; readonly value: string; readonly label?: string }
  | { readonly id: 'link'; readonly destination: string; readonly label?: string }
  | { readonly id: 'bullet-list'; readonly items: readonly string[] }
);

@Component({
  imports: [Heading],
  selector: 'tf-catalog-block',
  styleUrl: './catalog-block.scss',
  templateUrl: './catalog-block.html',
})
export class CatalogBlock {
  readonly block = input.required<ResolvedCatalogBlock>();

  protected readonly destination = computed(() => {
    const block = this.block();
    if (block.id !== 'link' || !/^https?:\/\//i.test(block.destination)) return;
    const url = URL.parse(block.destination);
    if (url && !url.username && !url.password) return url.href;
    return undefined;
  });

  protected readonly bullets = computed(() => {
    const block = this.block();
    return block.id === 'bullet-list' ? block.items.filter((item) => item.trim()) : [];
  });
}
