import { catalog, eligible, privateField, type Entry } from '../profile-forms/records';
import type { Evidence, Revision, Vocabulary, Term, Tag } from './context';
import type { Field } from '../workflow';

export function sources(
  entries: readonly Entry[],
  settings: Revision<Evidence>[],
  vocabulary: Vocabulary,
) {
  const evidence = new Map(settings.map((s) => [s.value.record, s]));
  const terms = new Map(vocabulary.terms.map((t) => [t.id, t]));
  const manualParents = new Set(
    entries.filter((entry) => entry.manualOnly).map((entry) => entry.id),
  );
  const tags = new Map<string, (Term & { approval: Tag['approval'] })[]>();
  for (const link of vocabulary.tags) {
    const term = terms.get(link.term);
    if (term) {
      const record = tags.get(link.record) ?? [];
      record.push({ ...term, approval: link.approval });
      tags.set(link.record, record);
    }
  }
  return entries.flatMap((entry) => {
    const fields = Object.entries(entry.fields).filter(
      ([key, value]) => eligible(entry, key) && !privateField(key) && value.trim(),
    );
    if (!fields.length) return [];
    const context = evidence.get(entry.id) ?? {
      version: 0,
      value: {
        record: entry.id,
        setting: 'Unknown' as const,
        roles: [],
        projects: [],
        excluded: false,
      },
    };
    const labels = tags.get(entry.id) ?? [];
    return [
      {
        id: entry.id,
        saved: !!entry.version,
        kind: entry.kind,
        parent: entry.parentId,
        fields,
        context,
        labels,
        manual:
          !!entry.manualOnly ||
          (!!entry.parentId && manualParents.has(entry.parentId)) ||
          fields.some(([key]) => entry.policies?.[key]?.manualOnly),
        text: fields.map(([, value]) => value).join(' - '),
        dates: fields
          .filter(([key]) =>
            catalog[entry.kind].fields.some((f) => f.key === key && f.editor === 'date'),
          )
          .map(([, value]) => value),
      },
    ];
  });
}
export type Source = ReturnType<typeof sources>[number];
export function match(row: Source, query: string) {
  const q = query.trim().toLowerCase();
  if (!q) return 'All';
  const includes = (v: string) => v.toLowerCase().includes(q);
  const tag = row.labels.find((t) => includes(t.name));
  if (tag) return 'Tag: ' + tag.name;
  for (const term of row.labels) {
    const alias = term.aliases.find(includes);
    if (alias) return 'Alias: ' + alias + ' (' + term.name + ')';
  }
  return includes(row.text) ? 'Profile text' : '';
}

// The editor has one editable slot per legacy section. Keep every other
// selected record as a separate snapshot so bullets never overwrite siblings.
export function snapshot(rows: Source[]) {
  const values: Record<Field, string> = {
    name: '',
    email: '',
    summary: '',
    education: '',
    project: '',
    achievement: '',
  };
  const extra: { id: string; heading: string; text: string }[] = [];
  for (const row of rows) {
    const fields = new Map(row.fields);
    function take(slot: Field, key: string) {
      const text = fields.get(key);
      if (text && !values[slot]) {
        values[slot] = text;
        fields.delete(key);
      }
    }
    switch (row.kind) {
      case 'About':
        take('name', 'displayName');
        take('summary', 'summary');
        break;
      case 'Contact':
        take('email', 'email');
        break;
      case 'Education':
        take('education', 'credential');
        break;
      case 'Project':
        take('project', fields.has('overview') ? 'overview' : 'name');
        break;
      case 'Achievement':
        take('achievement', 'text');
        break;
    }
    if (fields.size)
      extra.push({
        id: row.id,
        heading: catalog[row.kind].title,
        text: [...fields.values()].join(' - '),
      });
  }
  return { values, extra, recordIds: rows.map((r) => r.id) };
}
