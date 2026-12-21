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
  readonly note: string;
}
export interface Draft {
  readonly id: number;
  readonly role: string;
  readonly company: string;
  readonly job: string;
  // Keys identify the same individual fields in this single-record prototype.
  readonly source: Values;
  readonly version: number;
  readonly edits: Readonly<Partial<Record<Section, string>>>;
  readonly titles: typeof headings;
}
export const empty: Profile = {
  version: 1,
  note: '',
  values: { name: '', email: '', summary: '', project: '', achievement: '', education: '' },
};
export const mira: Profile = {
  version: 1,
  note: 'Client contact and budget',
  values: {
    name: 'Mira Rao',
    email: 'mira@example.org',
    summary: 'Engineer building tools for product teams.',
    project: 'Built an internal dashboard that showed deployment status to two teams.',
    achievement: 'Reduced checkout API latency by 28%.',
    education: 'BSc Computer Science',
  },
};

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
    sections: sections.map((key) => ({
      heading: draft?.titles[key] ?? headings[key],
      text: draft?.edits[key] ?? source[key],
    })),
  };
}
