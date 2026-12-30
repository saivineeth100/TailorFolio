import { recordSectionTitle, type ResumeContent, type ResolvedRecord } from 'resume-components';
import type { Entry, Kind } from './profile-forms/records';
import {
  capture,
  fields,
  isSelectable,
  selectRecord,
  type CapturedRecords,
  type Values,
} from './record-selection';

export const headings = {
  summary: 'Summary',
  project: 'Projects',
  achievement: 'Achievements',
  education: 'Education',
};
export type Section = keyof typeof headings;
export const sections = Object.keys(headings) as Section[];
export interface Profile {
  readonly version: number;
  readonly entries: readonly Entry[];
}
export interface Draft {
  readonly id: number;
  readonly label?: string;
  readonly jobId?: string;
  readonly role: string;
  readonly company: string;
  readonly job: string;
  readonly source: Values;
  readonly records: CapturedRecords['records'];
  readonly bindings: CapturedRecords['bindings'];
  readonly version: number;
  readonly edits: Readonly<Partial<Record<Section, string>>>;
  readonly titles: typeof headings;
}
export function master(entries: readonly Entry[], version: number): Profile {
  return { entries, version };
}
export const empty = master([], 1);

// Capture eligible fields only for a fork or a preview, outside the profile typing path.
function snapshot(profile: Profile) {
  const { values, records, bindings } = capture(profile.entries.map(selectRecord));
  return { source: values, records, bindings };
}

export function fork(
  from: Profile | Draft,
  id: number,
  role: string,
  company = '',
  job = '',
): Draft {
  const base =
    'source' in from
      ? from
      : {
          ...snapshot(from),
          version: from.version,
          edits: {},
          titles: headings,
        };
  return {
    id,
    role,
    company,
    job,
    ...('source' in from ? { jobId: from.jobId } : {}),
    source: base.source,
    records: base.records,
    bindings: base.bindings,
    version: base.version,
    edits: base.edits,
    titles: base.titles,
  };
}

export function project(profile: Profile, draft?: Draft): ResumeContent {
  const { source, bindings, records } = draft ?? snapshot(profile);
  const current = new Map(profile.entries.map((entry) => [entry.id, entry]));
  const groups = new Map<Kind, ResolvedRecord[]>();
  for (const record of records) {
    const entry = current.get(record.id);
    const accepted = Object.fromEntries(
      Object.entries(record.fields).filter(([key]) => isSelectable(entry, key)),
    );
    for (const field of fields) {
      const binding = bindings[field];
      if (binding?.recordId !== record.id) continue;
      if (field === 'name' || field === 'email') {
        delete accepted[binding.key];
      } else if (
        binding.editable &&
        isSelectable(entry, binding.key) &&
        draft?.edits[field] !== undefined
      ) {
        accepted[binding.key] = draft.edits[field];
      }
    }
    const items = groups.get(record.kind) ?? [];
    items.push({
      kind: record.kind,
      version: 1,
      fields: accepted,
      custom: record.custom
        .filter(({ key }) => isSelectable(entry, key))
        .map(({ label, value }) => ({ label, value })),
    });
    groups.set(record.kind, items);
  }
  return {
    name: visibleIdentity('name'),
    email: visibleIdentity('email'),
    sections: sections
      .filter((key) => !bindings[key] && draft?.edits[key])
      .map((key) => ({
        heading: draft?.titles[key] ?? headings[key],
        text: draft?.edits[key] ?? '',
      })),
    recordSections: Array.from(groups, ([kind, items]) => ({
      heading: sectionHeading(kind, draft),
      records: items,
    })),
  };

  function visibleIdentity(field: 'name' | 'email'): string {
    const binding = bindings[field];
    return binding && isSelectable(current.get(binding.recordId), binding.key) ? source[field] : '';
  }
}

const prototypeSection: Partial<Record<Kind, Section>> = {
  About: 'summary',
  Project: 'project',
  Achievement: 'achievement',
  Education: 'education',
};

function sectionHeading(kind: Kind, draft?: Draft): string {
  const slot = prototypeSection[kind];
  return slot && draft ? draft.titles[slot] : recordSectionTitle(kind);
}
