interface RecordDefinition {
  readonly section: string;
  readonly title?: string;
  readonly requiredTitle?: string;
  readonly details?: Readonly<Record<string, string>>;
  readonly paragraphs?: readonly string[];
  readonly bullets?: readonly string[];
  readonly dates?: 'range' | 'issued' | 'single' | 'last-used';
  readonly links?: readonly string[];
}

const credential: RecordDefinition = {
  section: 'Certifications',
  title: 'credential',
  requiredTitle: 'credential name',
  details: { issuer: 'Issuer', credentialId: 'Credential ID' },
  paragraphs: ['description', 'assessment', 'relevance'],
  bullets: ['topics'],
  dates: 'issued',
  links: ['verificationUrl'],
};

const proficiency: RecordDefinition = {
  section: 'Skills',
  title: 'label',
  requiredTitle: 'name',
  details: { alias: 'Display term', category: 'Group', proficiency: 'Proficiency' },
  paragraphs: ['example'],
  dates: 'last-used',
};

export const recordDefinitions = {
  About: {
    section: 'Summary',
    title: 'displayName',
    details: { headline: 'Headline', email: 'Email', phone: 'Phone', location: 'Location' },
    paragraphs: ['summary', 'objective'],
    links: ['website', 'social'],
  },
  Contact: {
    section: 'Contacts',
    title: 'label',
    details: { email: 'Email', phone: 'Phone', location: 'Location' },
    links: ['website', 'social'],
  },
  Employment: {
    section: 'Employment',
    title: 'title',
    requiredTitle: 'job title',
    details: {
      employer: 'Employer',
      location: 'Location',
      workType: 'Work type',
      skills: 'Skills',
      ownership: 'Ownership',
      scope: 'Scope',
    },
    dates: 'range',
    paragraphs: ['overview'],
    bullets: ['responsibilities'],
  },
  Achievement: {
    section: 'Achievements',
    details: { result: 'Result', unit: 'Unit', skills: 'Skills' },
    paragraphs: ['text'],
  },
  Education: {
    section: 'Education',
    title: 'credential',
    requiredTitle: 'qualification',
    details: {
      institution: 'Institution',
      field: 'Field of study',
      grade: 'Grade',
      honors: 'Honors',
      status: 'Status',
    },
    dates: 'range',
    paragraphs: ['thesis'],
    bullets: ['coursework'],
  },
  Course: {
    section: 'Courses',
    title: 'title',
    requiredTitle: 'course title',
    details: { institution: 'Institution', grade: 'Grade' },
    dates: 'range',
    paragraphs: ['description', 'outcomes'],
    bullets: ['modules'],
  },
  Project: {
    section: 'Projects',
    title: 'name',
    requiredTitle: 'project name',
    details: { role: 'Role', technologies: 'Technologies', collaborators: 'Collaborators' },
    dates: 'range',
    paragraphs: ['subtitle', 'purpose', 'overview', 'problem', 'approach', 'outcome'],
    links: ['links'],
  },
  Contribution: {
    section: 'Contributions',
    details: { result: 'Result', unit: 'Unit', skills: 'Skills' },
    paragraphs: ['text'],
  },
  Skill: proficiency,
  Language: { ...proficiency, section: 'Languages' },
  Certification: credential,
  License: { ...credential, section: 'Licenses' },
  Award: {
    section: 'Awards',
    title: 'title',
    requiredTitle: 'award title',
    details: { body: 'Awarding body' },
    dates: 'single',
    paragraphs: ['significance'],
    links: ['links'],
  },
  Publication: {
    section: 'Publications',
    title: 'title',
    requiredTitle: 'publication title',
    details: { authors: 'Authors', publisher: 'Publisher', identifier: 'Reference ID' },
    dates: 'single',
    paragraphs: ['abstract', 'contribution', 'citation'],
    links: ['links'],
  },
  Volunteering: {
    section: 'Volunteering',
    title: 'role',
    details: { organization: 'Organization' },
    dates: 'range',
    paragraphs: ['summary', 'impact'],
    bullets: ['duties'],
    links: ['links'],
  },
  Custom: {
    section: 'Custom sections',
    title: 'title',
    details: { heading: 'Heading' },
    dates: 'range',
    paragraphs: ['text'],
    links: ['links'],
  },
} satisfies Readonly<Record<string, RecordDefinition>>;

export type RecordKind = keyof typeof recordDefinitions;

export function definitionFor(kind: RecordKind): RecordDefinition {
  return recordDefinitions[kind];
}
