import { eligible, privateField, type Entry, type Kind } from './profile-forms/records';
import type { ResolvedRecord } from 'resume-components';

const candidates = {
  name: [{ kind: 'About', key: 'displayName', editable: false }],
  email: [
    { kind: 'Contact', key: 'email', editable: false },
    { kind: 'About', key: 'email', editable: false },
  ],
  summary: [{ kind: 'About', key: 'summary', editable: true }],
  project: [
    { kind: 'Project', key: 'overview', editable: true },
    { kind: 'Project', key: 'name', editable: false },
  ],
  achievement: [{ kind: 'Achievement', key: 'text', editable: true }],
  education: [{ kind: 'Education', key: 'credential', editable: false }],
} satisfies Record<string, readonly { kind: Kind; key: string; editable?: boolean }[]>;

export type Field = keyof typeof candidates;
export type Values = Readonly<Record<Field, string>>;
export const fields = Object.keys(candidates) as Field[];

interface Binding {
  readonly recordId: string;
  readonly key: string;
  readonly editable: boolean;
}

export interface SelectedRecord {
  readonly id: string;
  readonly kind: Kind;
  readonly fields: ResolvedRecord['fields'];
  readonly custom: readonly (NonNullable<ResolvedRecord['custom']>[number] & {
    readonly key: string;
  })[];
}

export interface CapturedRecords {
  readonly records: readonly SelectedRecord[];
  readonly values: Values;
  readonly bindings: Readonly<Partial<Record<Field, Binding>>>;
}

export function isSelectable(entry: Entry | undefined, key: string): boolean {
  return !privateField(key) && eligible(entry, key);
}

export function selectRecord(entry: Entry): SelectedRecord {
  const values: Record<string, string> = {};
  const custom: SelectedRecord['custom'][number][] = [];
  for (const [key, value] of Object.entries(entry.fields)) {
    if (!isSelectable(entry, key) || !value.trim()) continue;
    if (key.startsWith('custom.')) {
      const label = entry.policies?.[key]?.label;
      if (label?.trim()) custom.push({ key, label, value });
    } else {
      values[key] = value;
    }
  }
  return { id: entry.id, kind: entry.kind, fields: values, custom };
}

/** Keep prototype edit slots bound to the exact accepted record and field. */
export function capture(records: readonly SelectedRecord[]): CapturedRecords {
  const bindings: Partial<Record<Field, Binding>> = {};
  const values: Record<Field, string> = {
    name: '',
    email: '',
    summary: '',
    project: '',
    achievement: '',
    education: '',
  };

  for (const field of fields) {
    for (const candidate of candidates[field]) {
      const record = records.find(
        ({ kind, fields }) => kind === candidate.kind && fields[candidate.key],
      );
      if (!record) continue;
      values[field] = record.fields[candidate.key];
      bindings[field] = {
        recordId: record.id,
        key: candidate.key,
        editable: candidate.editable === true,
      };
      break;
    }
  }
  return { records, values, bindings };
}
