import { recordSectionTitle, type ResolvedRecord, type ResumeContent } from 'resume-components';
import { catalog, privateField, type Entry } from '../profile-forms/records';
import {
  preferenceKeys,
  type DraftChanges,
  type DraftCommand,
  type DraftContent,
  type DraftField,
  type Preference,
} from './draft-api';

export function fieldId(field: Pick<DraftField, 'item' | 'key'>) {
  return JSON.stringify([field.item, field.key]);
}

export function wording(field: DraftField) {
  return (
    (field.allowsWording ? field.replacement : null) ??
    (field.acceptedReview ? field.review?.text : undefined) ??
    field.base
  );
}

export function changeField(
  content: DraftContent,
  field: DraftField,
  update: Partial<DraftField>,
): DraftContent {
  return {
    ...content,
    fields: content.fields.map((current) =>
      fieldId(current) === fieldId(field) ? { ...current, ...update } : current,
    ),
  };
}

export function fieldsByItem(fields: readonly DraftField[]) {
  const groups = new Map<string, DraftField[]>();
  for (const field of fields) {
    const group = groups.get(field.item) ?? [];
    group.push(field);
    groups.set(field.item, group);
  }
  return groups;
}

export function setPreference(
  content: DraftContent,
  key: Preference,
  record: string,
  checked: boolean,
): DraftContent {
  const values = new Set(content.preferences[key]);
  if (checked) values.add(record);
  else values.delete(record);
  return { ...content, preferences: { ...content.preferences, [key]: [...values] } };
}

function sameOrder(a: readonly string[], b: readonly string[]) {
  return a.length === b.length && a.every((value, index) => value === b[index]);
}

function sameWording(a: DraftField, b: DraftField) {
  return a.replacement === b.replacement && a.acceptedReview === b.acceptedReview;
}

/** A saved edit can retain undo history while the fields and accepted sources still match. */
export function sameFieldContext(before: DraftContent, after: DraftContent) {
  const fields = new Map(after.fields.map((field) => [fieldId(field), field]));
  return (
    fields.size === before.fields.length &&
    before.fields.every((field) => {
      const current = fields.get(fieldId(field));
      return (
        current &&
        !field.acceptedReview &&
        field.base === current.base &&
        field.source?.record === current.source?.record &&
        field.source?.version === current.source?.version &&
        field.review?.version === current.review?.version &&
        field.unavailable === current.unavailable &&
        field.allowsWording === current.allowsWording
      );
    })
  );
}

export function changesFor(base: DraftContent, draft: DraftContent): DraftChanges {
  const commands: DraftCommand[] = [];
  const before = new Map(base.fields.map((field) => [fieldId(field), field]));
  for (const field of draft.fields) {
    const original = before.get(fieldId(field));
    if (!original) continue;
    const target = { item: field.item, key: field.key };
    if (!sameWording(original, field)) {
      const text = field.replacement ?? undefined;
      if (field.acceptedReview) {
        commands.push({
          ...target,
          action: text === undefined ? 'adopt-source' : 'keep-local',
          sourceVersion: field.acceptedReview,
          text,
        });
      } else {
        commands.push({ ...target, action: text === undefined ? 'reset' : 'replace', text });
      }
    }
    if (field.hidden !== original.hidden)
      commands.push({ ...target, action: field.hidden ? 'hide' : 'show' });
    if (field.locked !== original.locked)
      commands.push({ ...target, action: field.locked ? 'lock' : 'unlock' });
  }
  const preferenceChanged = preferenceKeys.some(
    (key) => !sameOrder([...base.preferences[key]].sort(), [...draft.preferences[key]].sort()),
  );
  return {
    commands,
    itemOrder: sameOrder(base.order, draft.order) ? undefined : draft.order,
    preferences: preferenceChanged ? draft.preferences : undefined,
  };
}

export interface Conflict {
  readonly id: string;
  readonly label: string;
  readonly latest: string;
  readonly mine: string;
  readonly applyMine?: (content: DraftContent) => DraftContent;
}

export function rebase(
  base: DraftContent,
  local: DraftContent,
  latest: DraftContent,
  label: (field: DraftField) => string,
  orderLabel: (order: readonly string[]) => string,
) {
  let content = latest;
  const conflicts: Conflict[] = [];
  const before = new Map(base.fields.map((field) => [fieldId(field), field]));
  const current = new Map(latest.fields.map((field) => [fieldId(field), field]));

  for (const mine of local.fields) {
    const id = fieldId(mine);
    const original = before.get(id);
    const saved = current.get(id);
    if (!original) continue;
    if (!saved) {
      if (
        !sameWording(original, mine) ||
        mine.hidden !== original.hidden ||
        mine.locked !== original.locked
      )
        conflicts.push({ id, label: label(mine), latest: 'Field removed', mine: wording(mine) });
      continue;
    }

    // Visibility and lock are independent of wording. If both tabs changed a boolean from
    // the same starting value, they chose the same outcome.
    if (mine.hidden !== original.hidden)
      content = changeField(content, saved, { hidden: mine.hidden });
    if (mine.locked !== original.locked)
      content = changeField(content, saved, { locked: mine.locked });
    if (sameWording(original, mine)) continue;

    const alreadyAccepted =
      mine.acceptedReview !== undefined && mine.acceptedReview === saved.source?.version;
    const needsReview = mine.acceptedReview !== undefined && !alreadyAccepted;
    const acceptedReview = needsReview ? mine.acceptedReview : undefined;
    const canKeep =
      (mine.replacement === null || saved.allowsWording) &&
      (!needsReview || acceptedReview === saved.review?.version);
    const applyMine = (content: DraftContent) =>
      changeField(content, saved, {
        replacement: mine.replacement,
        acceptedReview,
      });
    if (mine.replacement === saved.replacement && !needsReview) continue;
    if (
      canKeep &&
      sameWording(original, saved) &&
      (alreadyAccepted || original.source?.version === saved.source?.version)
    ) {
      content = applyMine(content);
    } else {
      conflicts.push({
        id,
        label: label(saved),
        latest: saved.unavailable ? 'Source unavailable' : wording(saved),
        mine:
          mine.replacement ?? (mine.acceptedReview ? mine.review?.text : mine.base) ?? mine.base,
        applyMine: canKeep ? applyMine : undefined,
      });
    }
  }

  for (const key of preferenceKeys) {
    const previous = base.preferences[key];
    const next = local.preferences[key];
    for (const record of new Set([...previous, ...next])) {
      if (previous.includes(record) !== next.includes(record)) {
        content = setPreference(content, key, record, next.includes(record));
      }
    }
  }
  if (!sameOrder(base.order, local.order) && !sameOrder(local.order, latest.order)) {
    if (sameOrder(base.order, latest.order)) {
      content = { ...content, order: local.order };
    } else {
      const latestIds = new Set(latest.order);
      const sameItems =
        local.order.length === latestIds.size && local.order.every((item) => latestIds.has(item));
      conflicts.push({
        id: 'order',
        label: 'Content order',
        latest: orderLabel(latest.order),
        mine: orderLabel(local.order),
        applyMine: sameItems ? (content) => ({ ...content, order: local.order }) : undefined,
      });
    }
  }
  return { content, conflicts };
}

export function fieldLabel(field: DraftField, entry?: Entry) {
  if (!field.source) return 'Resume-only text';
  return (
    entry?.policies?.[field.key]?.label ??
    (entry && catalog[entry.kind].fields.find(({ key }) => key === field.key)?.label) ??
    field.key.charAt(0).toUpperCase() +
      field.key.slice(1).replace(/[A-Z]/g, (letter) => ' ' + letter.toLowerCase())
  );
}

export function draftPreview(
  content: DraftContent,
  entries: ReadonlyMap<string, Entry>,
): ResumeContent {
  const groups = fieldsByItem(content.fields);
  const recordSections: { heading: string; records: ResolvedRecord[] }[] = [];
  let name = '';
  let email = '';
  for (const item of content.order) {
    const fields = groups.get(item) ?? [];
    const source = fields[0]?.source;
    const entry = source ? entries.get(source.record) : undefined;
    if (!fields.length || (source && !entry)) continue;
    const kind = entry?.kind ?? 'Custom';
    const heading = source ? recordSectionTitle(kind) : 'Additional information';
    const values = new Map<string, string>();
    const custom: { label: string; value: string }[] = [];
    for (const field of fields) {
      if (field.hidden || field.unavailable || privateField(field.key)) continue;
      const value = wording(field);
      if (field.key === 'displayName' && kind === 'About' && !name) name = value;
      else if (field.key === 'email' && (kind === 'About' || kind === 'Contact') && !email)
        email = value;
      else if (field.key.startsWith('custom.'))
        custom.push({ label: fieldLabel(field, entry), value });
      else values.set(field.key, value);
    }
    if (!values.size && !custom.length) continue;
    const record = { kind, version: 1, fields: Object.fromEntries(values), custom };
    const previous = recordSections.at(-1);
    if (previous?.heading === heading) previous.records.push(record);
    else recordSections.push({ heading, records: [record] });
  }
  return { name, email, sections: [], recordSections };
}
