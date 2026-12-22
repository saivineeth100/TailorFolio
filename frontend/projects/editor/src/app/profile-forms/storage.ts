import type { Account } from 'core';
import { EMPTY, expand, map, filter, last, switchMap } from 'rxjs';
import { defaults, kinds, locked, type Entry, type Policy, type Kind } from './records';

export function object(value: unknown): value is Record<string, unknown> {
  return !!value && typeof value === 'object' && !Array.isArray(value);
}
export function guid(value: unknown): value is string {
  return typeof value === 'string' && /^[a-f\d]{8}-(?:[a-f\d]{4}-){3}[a-f\d]{12}$/i.test(value);
}
function kind(value: unknown): value is Kind {
  return kinds.some((k) => k === value);
}
function read(raw: unknown, workspace: string): Entry {
  if (!object(raw)) throw new Error('Invalid entry');
  const { id, kind: family, version, manualOnly, parentId, fields } = raw;
  if (
    raw['workspace'] !== workspace ||
    !guid(id) ||
    !kind(family) ||
    typeof version !== 'number' ||
    !Number.isSafeInteger(version) ||
    version < 1 ||
    typeof manualOnly !== 'boolean' ||
    !(parentId === null || guid(parentId)) ||
    !Array.isArray(fields)
  )
    throw new Error('Invalid entry');
  const values = new Map<string, string>();
  const policies = new Map<string, Policy>();
  for (const item of fields) {
    if (!object(item)) throw new Error('Invalid field');
    const { key, value, visibility, manualOnly, label, descriptive } = item;
    if (
      typeof key !== 'string' ||
      values.has(key) ||
      typeof value !== 'string' ||
      typeof manualOnly !== 'boolean' ||
      !(visibility === 'Private' || visibility === 'Hidden' || visibility === 'Eligible') ||
      (locked(key) && visibility !== 'Private') ||
      !(label == null || typeof label === 'string') ||
      typeof descriptive !== 'boolean'
    )
      throw new Error('Invalid field');
    values.set(key, value);
    policies.set(key, { visibility, manualOnly, label, descriptive });
  }
  return {
    id,
    kind: family,
    version,
    parentId: parentId ?? undefined,
    manualOnly,
    fields: Object.fromEntries(values),
    policies: Object.fromEntries(policies),
  };
}

export function loadProfile(account: Account) {
  return account.workspace().pipe(
    switchMap((workspace) => {
      const entries = new Map<string, Entry>();
      return account.profilePage(workspace).pipe(
        expand((page) => {
          let cursor: string | undefined;
          for (const raw of page.entries) {
            const entry = read(raw, workspace);
            if (entries.has(entry.id)) throw new Error('Repeated entry');
            entries.set(entry.id, entry);
            cursor = entry.id;
          }
          if (page.next === null) return EMPTY;
          if (page.next !== cursor) throw new Error('Invalid cursor');
          return account.profilePage(workspace, page.next);
        }),
        filter((page) => page.next === null),
        last(),
        map(() => ({ workspace, entries: [...entries.values()] })),
      );
    }),
  );
}

export function editFor(entry: Entry) {
  if (!entry.requestId) throw new Error('Missing request');
  return {
    id: entry.id,
    kind: entry.kind,
    expectedVersion: entry.version ?? 0,
    requestId: entry.requestId,
    parentId: entry.parentId,
    manualOnly: entry.manualOnly ?? false,
    fields: Object.entries(entry.fields)
      .filter(([, value]) => value.trim())
      .map(([key, value]) => ({ key, value, ...(entry.policies?.[key] ?? defaults) })),
  };
}
