type Editor = 'text' | 'long' | 'date' | 'email' | 'flag' | 'tel';
export interface Field {
  key: string;
  label: string;
  editor: Editor;
}
function field(key: string, label: string, editor: Editor = 'text'): Field {
  return { key, label, editor };
}
const dates = [
  field('start', 'Start date', 'date'),
  field('end', 'End date', 'date'),
  field('ongoing', 'Ongoing', 'flag'),
];
const location = field('location', 'Location');
const links = field('links', 'Links', 'long');
const result = [
  field('result', 'Measured result'),
  field('unit', 'Unit'),
  field('skills', 'Skills'),
];
const skills = [
  field('label', 'Name'),
  field('category', 'Category'),
  field('proficiency', 'Proficiency'),
  field('example', 'Supporting example', 'long'),
  field('lastUsed', 'Last used', 'date'),
];
const credential = [
  field('credential', 'Credential'),
  field('issuer', 'Issuer'),
  field('issued', 'Issue date', 'date'),
  field('expiry', 'Expiry date', 'date'),
  field('nonExpiring', 'Does not expire', 'flag'),
  field('renewal', 'Renewal date', 'date'),
  field('credentialId', 'Credential ID'),
  field('verificationUrl', 'Verification URL'),
  field('description', 'Description', 'long'),
  field('topics', 'Covered topics', 'long'),
  field('assessment', 'Assessment type'),
];

function section(title: string, singular: string, fields: Field[]) {
  return {
    title,
    singular,
    fields: [
      ...fields,
      field('context', 'Context', 'long'),
      field('notes', 'Private note', 'long'),
    ],
  };
}

export const catalog = {
  About: section('About', 'introduction', [
    field('displayName', 'Display name'),
    field('headline', 'Headline'),
    location,
    field('summary', 'Summary', 'long'),
    field('objective', 'Career objective', 'long'),
  ]),
  Contact: section('Contacts', 'contact', [
    field('label', 'Label'),
    field('email', 'Email', 'email'),
    field('phone', 'Phone', 'tel'),
    field('website', 'Website'),
    field('social', 'Social link'),
    location,
  ]),
  Employment: section('Employment', 'role', [
    field('employer', 'Employer'),
    field('title', 'Job title'),
    location,
    field('workType', 'Work type'),
    ...dates,
    field('overview', 'Role overview', 'long'),
    field('responsibilities', 'Responsibilities', 'long'),
    field('skills', 'Skills'),
  ]),
  Achievement: section('Achievements', 'achievement', [
    field('text', 'What did you achieve?', 'long'),
    ...result,
    field('alternative', 'Alternative wording', 'long'),
    field('evidence', 'Private evidence', 'long'),
  ]),
  Education: section('Education', 'qualification', [
    field('institution', 'Institution'),
    field('credential', 'Degree or credential'),
    field('field', 'Field of study'),
    ...dates,
    field('grade', 'Grade'),
    field('coursework', 'Coursework', 'long'),
    field('honors', 'Honors'),
  ]),
  Course: section('Courses', 'course', [
    field('title', 'Course title'),
    field('institution', 'Institution'),
    ...dates,
    field('outcomes', 'Learning outcomes', 'long'),
    field('grade', 'Grade'),
  ]),
  Project: section('Projects', 'project', [
    field('name', 'Project name'),
    field('purpose', 'Purpose', 'long'),
    field('overview', 'Overview', 'long'),
    field('role', 'Your role'),
    ...dates,
    field('technologies', 'Technologies'),
    links,
  ]),
  Contribution: section('Contributions', 'contribution', [
    field('text', 'Your contribution', 'long'),
    ...result,
  ]),
  Skill: section('Skills', 'skill', skills),
  Language: section('Languages', 'language', skills),
  Certification: section('Certifications', 'certification', credential),
  License: section('Licenses', 'license', credential),
  Award: section('Awards', 'award', [
    field('title', 'Award title'),
    field('body', 'Awarding body'),
    field('start', 'Date', 'date'),
    field('significance', 'Significance', 'long'),
    links,
  ]),
  Publication: section('Publications', 'publication', [
    field('title', 'Title'),
    field('authors', 'Authors'),
    field('publisher', 'Publisher'),
    field('start', 'Publication date', 'date'),
    field('identifier', 'Reference ID'),
    field('abstract', 'Abstract', 'long'),
    links,
  ]),
  Volunteering: section('Volunteering', 'volunteer role', [
    field('organization', 'Organization'),
    field('role', 'Role'),
    ...dates,
    field('duties', 'Duties', 'long'),
    field('impact', 'Impact', 'long'),
  ]),
  Custom: section('Custom sections', 'entry', [
    field('heading', 'Section heading'),
    field('title', 'Entry title'),
    ...dates,
    field('text', 'Description', 'long'),
    links,
  ]),
};
export type Kind = keyof typeof catalog;
export const kinds = Object.keys(catalog) as Kind[];
export const parents: Partial<Record<Kind, Kind[]>> = {
  Achievement: ['Employment', 'Project', 'Volunteering'],
  Contribution: ['Project'],
  Course: ['Education'],
};
export type Visibility = 'Private' | 'Hidden' | 'Eligible';
export interface Policy {
  visibility: Visibility;
  manualOnly: boolean;
  label?: string | null;
  descriptive?: boolean;
}
export const defaults: Policy = { visibility: 'Private', manualOnly: false };
export interface Entry {
  readonly version?: number;
  readonly requestId?: string;
  readonly manualOnly?: boolean;
  readonly policies?: Readonly<Record<string, Policy>>;
  readonly id: string;
  readonly kind: Kind;
  readonly parentId?: string;
  readonly fields: Readonly<Record<string, string>>;
}

export function caption(entry: Entry) {
  const labels = catalog[entry.kind].fields
    .filter((f) => !privateField(f.key))
    .map((f) => entry.fields[f.key]?.trim())
    .filter(Boolean)
    .slice(0, 2);
  return labels.join(' - ').slice(0, 80) || 'Untitled ' + catalog[entry.kind].singular;
}
export function locked(key: string) {
  return key === 'notes' || key === 'evidence';
}
export function eligible(entry: Entry | undefined, key: string) {
  return !locked(key) && entry?.policies?.[key]?.visibility === 'Eligible';
}
export function privateField(key: string) {
  return ['notes', 'evidence', 'credentialId', 'context', 'alternative'].includes(key);
}

export function duplicateKey(entry: Entry) {
  const fields = entry.fields;
  if (entry.kind !== 'Employment' || !fields['employer']?.trim() || !fields['title']?.trim())
    return '';
  return JSON.stringify(
    ['employer', 'title', 'start', 'end', 'ongoing'].map(
      (key) => fields[key]?.trim().replace(/\s+/g, ' ').toLowerCase() || '',
    ),
  );
}

// Compare only the precision both dates share. Never infer January from a year.
function validDate(value: string) {
  if (!/^\d{4}(-\d{2}(-\d{2})?)?$/.test(value)) return false;
  const [year, month = 1, day = 1] = value.split('-').map(Number);
  const leap = year % 4 === 0 && (year % 100 !== 0 || year % 400 === 0);
  return (
    year > 0 &&
    month >= 1 &&
    month <= 12 &&
    day >= 1 &&
    day <= [31, leap ? 29 : 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31][month - 1]
  );
}
export function dateErrors(entry: Entry) {
  const errors: Record<string, string> = {};
  const values = entry.fields;
  for (const field of catalog[entry.kind].fields) {
    const value = values[field.key]?.trim();
    if (field.editor === 'date' && value && !validDate(value))
      errors[field.key] = 'Enter a valid year, YYYY-MM or YYYY-MM-DD.';
  }
  for (const [from, to, flag] of [
    ['start', 'end', 'ongoing'],
    ['issued', 'expiry', 'nonExpiring'],
  ]) {
    const start = values[from]?.trim(),
      end = values[to]?.trim();
    if (!end || errors[to]) continue;
    if (values[flag] === 'true')
      errors[to] =
        flag === 'ongoing'
          ? 'Clear the end date or change Ongoing.'
          : 'Clear the expiry date or change Does not expire.';
    else if (start && !errors[from]) {
      const precision = Math.min(start.length, end.length);
      if (start.slice(0, precision) > end.slice(0, precision))
        errors[to] =
          to === 'end'
            ? 'End date cannot be before start date.'
            : 'Expiry cannot be before issue date.';
    }
  }
  return errors;
}
