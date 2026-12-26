import { isPartialDate, webDestination } from '../catalog/block-values';
import type { ResolvedCatalogBlock } from '../catalog/catalog-block/catalog-block';
import { definitionFor, type RecordKind } from './record-definitions';

export interface ResolvedRecord {
  readonly kind: RecordKind;
  readonly version: number;
  readonly variant?: 'standard' | 'compact';
  readonly fields: Readonly<Record<string, string>>;
  readonly custom?: readonly { readonly label: string; readonly value: string }[];
}

export interface RecordSection {
  readonly heading: string;
  readonly records: readonly ResolvedRecord[];
}

export function recordSectionTitle(kind: RecordKind): string {
  return definitionFor(kind).section;
}

type DateBlock = Extract<ResolvedCatalogBlock, { id: 'date-range' }>;

export interface RecordPresentation {
  readonly title?: string;
  readonly compact: boolean;
  readonly details: readonly ResolvedCatalogBlock[];
  readonly content: readonly ResolvedCatalogBlock[];
  readonly repair?: string;
}

export function presentRecord(record: ResolvedRecord): RecordPresentation | undefined {
  const definition = definitionFor(record.kind);
  if (
    !definition ||
    record.version !== 1 ||
    (record.variant !== undefined && record.variant !== 'standard' && record.variant !== 'compact')
  )
    return undefined;

  const value = (key: string) => record.fields[key]?.trim() || undefined;
  const title = definition.title ? value(definition.title) : undefined;
  const details: ResolvedCatalogBlock[] = [];
  for (const [key, label] of Object.entries(definition.details ?? {})) {
    const text = value(key);
    if (text) details.push({ id: 'contact-item', version: 1, label, value: text });
  }

  const date = (key: string) => {
    const text = value(key);
    return text && isPartialDate(text) ? text : undefined;
  };
  function dates(start?: string, end?: string, label?: string) {
    if (start || end)
      details.push({ id: 'date-range', version: 1, start, end, label } satisfies DateBlock);
  }
  switch (definition.dates) {
    case 'range':
      dates(date('start'), date('end'));
      if (value('ongoing') === 'true' && !date('end'))
        details.push({ id: 'contact-item', version: 1, value: 'Ongoing' });
      break;
    case 'issued':
      dates(date('issued'), undefined, 'Issued');
      dates(date('expiry'), undefined, 'Expires');
      dates(date('renewal'), undefined, 'Renewal');
      if (value('nonExpiring') === 'true' && !date('expiry'))
        details.push({ id: 'contact-item', version: 1, value: 'Does not expire' });
      break;
    case 'single':
      dates(date('start'));
      break;
    case 'last-used':
      dates(date('lastUsed'), undefined, 'Last used');
      break;
  }

  const content: ResolvedCatalogBlock[] = [];
  for (const key of definition.paragraphs ?? []) {
    const text = value(key);
    if (text) content.push({ id: 'text', version: 1, text });
  }
  for (const key of definition.bullets ?? []) {
    const items = value(key)
      ?.split(/\r?\n/)
      .filter((line) => line.trim());
    if (items?.length) content.push({ id: 'bullet-list', version: 1, items });
  }
  for (const key of definition.links ?? []) {
    const links = value(key)
      ?.split(/\r?\n/)
      .flatMap((line) => {
        const url = webDestination(line.trim());
        return url ? [url] : [];
      });
    for (const destination of links ?? []) {
      const label =
        key === 'verificationUrl'
          ? 'Verify credential'
          : record.kind === 'Project' && links?.length === 1
            ? value('caption')
            : undefined;
      details.push({ id: 'link', version: 1, destination, label });
    }
  }
  for (const custom of record.custom ?? []) {
    if (custom.label.trim() && custom.value.trim())
      content.push({ id: 'contact-item', version: 1, label: custom.label, value: custom.value });
  }

  if (details.length === 0 && content.length === 0 && (!title || record.kind === 'Contact'))
    return undefined;

  return {
    title,
    compact: record.variant === 'compact',
    details,
    content,
    repair: !title ? definition.requiredTitle : undefined,
  };
}
