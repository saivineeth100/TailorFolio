import { catalog, kinds, type Entry } from '../profile-forms/records';
import type { Evidence, Revision, Vocabulary, Term, Tag } from './context';
import { selectRecord } from '../record-selection';
import type { DraftSelection } from '../fork-editor/draft-api';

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
    const selected = selectRecord(entry);
    const fields = Object.entries(selected.fields);
    if (!fields.length && !selected.custom.length) return [];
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
        version: entry.requestId ? undefined : entry.version,
        kind: entry.kind,
        parent: entry.parentId,
        fields,
        selected,
        context,
        labels,
        manual:
          !!entry.manualOnly ||
          (!!entry.parentId && manualParents.has(entry.parentId)) ||
          fields.some(([key]) => entry.policies?.[key]?.manualOnly) ||
          selected.custom.some(({ key }) => entry.policies?.[key]?.manualOnly),
        text: [...fields.map(([, value]) => value), ...selected.custom.map((f) => f.value)].join(
          ' - ',
        ),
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

export function draftSelections(rows: readonly Source[]): DraftSelection[] {
  const ordered = [...rows].sort((a, b) => kinds.indexOf(a.kind) - kinds.indexOf(b.kind));
  return ordered.flatMap((row) =>
    row.version
      ? [
          {
            record: row.id,
            version: row.version,
            fields: [
              ...row.fields.map(([key]) => key),
              ...row.selected.custom.map(({ key }) => key),
            ],
          },
        ]
      : [],
  );
}
