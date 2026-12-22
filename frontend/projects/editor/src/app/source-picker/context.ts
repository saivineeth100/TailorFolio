import { guid, object } from '../profile-forms/storage';

export const settings = [
  'Unknown',
  'PaidWork',
  'PersonalProject',
  'AssessedCourse',
  'Certificate',
  'Volunteer',
  'SelfStudy',
] as const;
export interface Evidence {
  record: string;
  setting: (typeof settings)[number];
  roles: string[];
  projects: string[];
  excluded: boolean;
}
export interface Term {
  id: string;
  name: string;
  aliases: string[];
}
export interface Tag {
  record: string;
  term: string;
  approval: 'Entered' | 'Confirmed';
}
export interface Vocabulary {
  terms: Term[];
  tags: Tag[];
}
export interface JobSummary {
  id: string;
  label: string;
  role: string;
  date: string;
  company: string | null;
}
export interface Job extends JobSummary {
  description: string | null;
  excludedRecords: string[];
}
export interface Revision<T> {
  version: number;
  value: T;
}

function list<T>(raw: unknown, check: (v: unknown) => v is T): raw is T[] {
  return Array.isArray(raw) && raw.every(check);
}
function text(v: unknown): v is string {
  return typeof v === 'string';
}
function summary(v: unknown): v is JobSummary {
  return (
    object(v) &&
    guid(v['id']) &&
    text(v['label']) &&
    text(v['role']) &&
    text(v['date']) &&
    (v['company'] === null || text(v['company']))
  );
}
function evidence(v: unknown): v is Evidence {
  return (
    object(v) &&
    guid(v['record']) &&
    settings.some((s) => s === v['setting']) &&
    list(v['roles'], guid) &&
    list(v['projects'], guid) &&
    typeof v['excluded'] === 'boolean'
  );
}
function term(v: unknown): v is Term {
  return object(v) && guid(v['id']) && text(v['name']) && list(v['aliases'], text);
}
function tag(v: unknown): v is Tag {
  return (
    object(v) &&
    guid(v['term']) &&
    guid(v['record']) &&
    (v['approval'] === 'Entered' || v['approval'] === 'Confirmed')
  );
}
export function version(v: unknown) {
  if (
    !object(v) ||
    typeof v['version'] !== 'number' ||
    !Number.isSafeInteger(v['version']) ||
    v['version'] < 0
  )
    throw Error('Invalid version');
  return v['version'];
}
export function readJob(raw: unknown): Revision<Job> {
  const value = object(raw) ? raw['value'] : null;
  if (
    !object(value) ||
    !list(value['excludedRecords'], guid) ||
    !(value['description'] === null || text(value['description'])) ||
    !summary(value)
  )
    throw Error('Invalid job');
  return {
    version: version(raw),
    value: {
      ...value,
      description: value['description'],
      excludedRecords: value['excludedRecords'],
    },
  };
}
export function readJobs(raw: unknown) {
  if (!list(raw, summary)) throw Error('Invalid jobs');
  return raw;
}
export function readEvidence(raw: unknown) {
  if (!Array.isArray(raw)) throw Error('Invalid settings');
  return raw.map((item: unknown) => {
    if (!object(item) || !evidence(item['value'])) throw Error('Invalid evidence');
    return { version: version(item), value: item['value'] };
  });
}
export function readVocabulary(raw: unknown): Revision<Vocabulary> {
  const v = object(raw) ? raw['value'] : null;
  if (!object(v) || !list(v['terms'], term) || !list(v['tags'], tag))
    throw Error('Invalid vocabulary');
  return { version: version(raw), value: { terms: v['terms'], tags: v['tags'] } };
}
export function readPreview(raw: unknown) {
  if (!object(raw) || !list(raw['affected'], guid)) throw Error('Invalid preview');
  return { version: version(raw), affected: raw['affected'] };
}

export function toggle(ids: string[], id: string) {
  return ids.includes(id) ? ids.filter((x) => x !== id) : [...ids, id];
}

export function mergeTerms(v: Vocabulary, from: string, to: string): Vocabulary {
  const removed = v.terms.find((t) => t.id === from);
  if (!removed || from === to || !v.terms.some((t) => t.id === to)) throw Error('Choose two tags');
  const terms = v.terms
    .filter((t) => t !== removed)
    .map((t) =>
      t.id !== to ? t : { ...t, aliases: [...t.aliases, removed.name, ...removed.aliases] },
    );
  const linked = new Set(v.tags.filter((t) => t.term === to).map((t) => t.record));
  const tags = v.tags
    .filter((t) => t.term !== from || !linked.has(t.record))
    .map((t) => (t.term === from ? { ...t, term: to } : t));
  return { terms, tags };
}
