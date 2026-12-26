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
  readonly selection: CapturedRecords;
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
  const selection = capture(entries.map(selectRecord));
  return { entries, version, selection };
}
export const empty = master([], 1);
export const mira = master(
  [
    {
      id: 'about',
      kind: 'About',
      policies: {
        displayName: { visibility: 'Eligible', manualOnly: false },
        summary: { visibility: 'Eligible', manualOnly: false },
      },
      fields: {
        displayName: 'Mira Rao',
        summary: 'Engineer building tools for product teams.',
        notes: 'Client contact and budget',
      },
    },
    {
      id: 'contact',
      kind: 'Contact',
      policies: { email: { visibility: 'Eligible', manualOnly: false } },
      fields: { email: 'mira@example.org' },
    },
    {
      id: 'project',
      kind: 'Project',
      policies: { overview: { visibility: 'Eligible', manualOnly: false } },
      fields: {
        overview: 'Built an internal dashboard that showed deployment status to two teams.',
      },
    },
    {
      id: 'achievement',
      kind: 'Achievement',
      policies: { text: { visibility: 'Eligible', manualOnly: false } },
      fields: { text: 'Reduced checkout API latency by 28%.' },
    },
    {
      id: 'education',
      kind: 'Education',
      policies: { credential: { visibility: 'Eligible', manualOnly: false } },
      fields: { credential: 'BSc Computer Science' },
    },
  ],
  1,
);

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
          source: from.selection.values,
          records: from.selection.records,
          bindings: from.selection.bindings,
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

export const examples: readonly Draft[] = [
  {
    ...fork(mira, 1, 'Platform engineer', 'Northwind Studio'),
    edits: {
      summary: 'Platform engineer building tools for deployment teams.',
      project: 'Built a dashboard to track deployment status.',
      achievement: 'Reduced checkout API latency by 28%.',
    },
  },
  {
    ...fork(mira, 2, 'Team lead', 'Atlas Labs'),
    edits: {
      summary: 'Engineering lead focused on mentoring and collaboration.',
      project: 'Built a dashboard that gave two teams a shared view of deployments.',
      achievement: 'Cut checkout API latency by 28%.',
    },
  },
];

export function project(profile: Profile, draft?: Draft): ResumeContent {
  const source = draft?.source ?? profile.selection.values;
  const bindings = draft?.bindings ?? profile.selection.bindings;
  const records = draft?.records ?? profile.selection.records;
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

export function currentSource(
  profile: Profile,
  draft: Draft,
  section: Section,
): string | undefined {
  const binding = draft.bindings[section];
  if (!binding) return;
  const entry = profile.entries.find(({ id }) => id === binding.recordId);
  return isSelectable(entry, binding.key) ? entry?.fields[binding.key] : undefined;
}
