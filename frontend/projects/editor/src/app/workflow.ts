import { eligible, type Entry, type Kind } from './profile-forms/records';
import type { ResumeContent } from 'resume-components';

export const headings = {
  summary: 'Summary',
  project: 'Projects',
  achievement: 'Achievements',
  education: 'Education',
};
export type Section = keyof typeof headings;
export const sections = Object.keys(headings) as Section[];
export type Field = Section | 'name' | 'email';
type Values = Readonly<Record<Field, string>>;
export interface Profile {
  readonly values: Values;
  readonly version: number;
  readonly entries: readonly Entry[];
}
export interface Draft {
  readonly id: number;
  readonly label?: string;
  readonly jobId?: string;
  readonly extra?: readonly { id: string; heading: string; text: string }[];
  readonly recordIds?: readonly string[];
  readonly role: string;
  readonly company: string;
  readonly job: string;
  // Keys identify the same individual fields in this single-record prototype.
  readonly source: Values;
  readonly version: number;
  readonly edits: Readonly<Partial<Record<Section, string>>>;
  readonly titles: typeof headings;
}
// Use the first eligible value for each sample or master preview field. The picker preserves additional records.
export function master(entries: readonly Entry[], version: number): Profile {
  const first = (kind: Kind, key: string) =>
    entries.find((e) => e.kind === kind && eligible(e, key) && e.fields[key])?.fields[key] ?? '';
  return {
    entries,
    version,
    values: {
      name: first('About', 'displayName'),
      email: first('Contact', 'email'),
      summary: first('About', 'summary'),
      project: first('Project', 'overview') || first('Project', 'name'),
      achievement: first('Achievement', 'text'),
      education: first('Education', 'credential'),
    },
  };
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
      : { source: from.values, version: from.version, edits: {}, titles: headings };
  return {
    id,
    role,
    company,
    job,
    ...('source' in from
      ? { extra: from.extra, recordIds: from.recordIds, jobId: from.jobId }
      : {}),
    source: base.source,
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
  const source = draft?.source ?? profile.values;
  return {
    name: source.name,
    email: source.email,
    sections: [
      ...sections.map((key) => ({
        heading: draft?.titles[key] ?? headings[key],
        text: draft?.edits[key] ?? source[key],
      })),
      ...(draft?.extra ?? []).map(({ heading, text }) => ({ heading, text })),
    ],
  };
}
