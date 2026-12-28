import type { Account } from 'core';
import { EMPTY, expand, map, reduce } from 'rxjs';
import { guid, object } from '../profile-forms/storage';

export interface DraftReference {
  readonly id: string;
  readonly version: number;
}

export interface DraftSummary extends DraftReference {
  readonly title: string;
  readonly created: string;
  readonly application?: string | null;
}

export const preferenceKeys = ['pinned', 'preferred', 'excluded'] as const;
export type Preference = (typeof preferenceKeys)[number];
export type Preferences = Readonly<Record<Preference, readonly string[]>>;

export interface DraftField {
  readonly item: string;
  readonly key: string;
  readonly source: { readonly record: string; readonly version: number } | null;
  readonly base: string;
  readonly replacement: string | null;
  readonly hidden: boolean;
  readonly locked: boolean;
  readonly unavailable: boolean;
  readonly allowsWording: boolean;
  readonly review: { readonly version: number; readonly text: string } | null;
  readonly acceptedReview?: number;
}

export interface DraftContent {
  readonly fields: readonly DraftField[];
  readonly order: readonly string[];
  readonly preferences: Preferences;
}

export interface DraftSnapshot {
  readonly draft: DraftSummary;
  readonly content: DraftContent;
}

export interface DraftSelection {
  readonly record: string;
  readonly version: number;
  readonly fields: readonly string[];
}

export interface CreateDraft {
  readonly title: string;
  readonly application: string | null;
  readonly expectedApplicationVersion?: number;
  readonly selections: readonly DraftSelection[];
  readonly originalText: readonly string[];
}

export interface DraftCommand {
  readonly item: string;
  readonly key: string;
  readonly action:
    'replace' | 'reset' | 'show' | 'hide' | 'lock' | 'unlock' | 'adopt-source' | 'keep-local';
  readonly text?: string;
  readonly sourceVersion?: number;
}

export interface DraftChanges {
  readonly commands: readonly DraftCommand[];
  readonly itemOrder?: readonly string[];
  readonly preferences?: Preferences;
}

export interface EditDraft extends DraftChanges {
  readonly requestId: string;
  readonly expectedVersion: number;
}

function invalid(): never {
  throw new Error('Invalid draft response');
}
function version(value: unknown): value is number {
  return typeof value === 'number' && Number.isSafeInteger(value) && value > 0;
}
function reference(value: unknown): DraftReference {
  if (!object(value) || !guid(value['id']) || !version(value['version'])) return invalid();
  return { id: value['id'], version: value['version'] };
}
function summary(value: unknown): DraftSummary {
  if (!object(value) || typeof value['title'] !== 'string' || typeof value['created'] !== 'string')
    return invalid();
  const application = value['application'];
  if (application !== undefined && application !== null && !guid(application)) return invalid();
  return { ...reference(value), title: value['title'], created: value['created'], application };
}
function ids(value: unknown): string[] {
  if (!Array.isArray(value) || !value.every(guid) || new Set(value).size !== value.length)
    return invalid();
  return value;
}

function field(value: unknown, workspace: string, draft: string): DraftField {
  if (!object(value)) return invalid();
  const {
    target,
    source,
    baseText,
    replacement,
    hidden,
    locked,
    sourceUnavailable,
    review,
    allowsWording,
  } = value;
  if (
    !object(target) ||
    !object(target['item']) ||
    !guid(target['item']['value']) ||
    !object(target['item']['draft']) ||
    target['item']['draft']['workspace'] !== workspace ||
    target['item']['draft']['value'] !== draft ||
    !object(target['key']) ||
    typeof target['key']['value'] !== 'string' ||
    typeof baseText !== 'string' ||
    !(replacement === null || typeof replacement === 'string') ||
    typeof hidden !== 'boolean' ||
    typeof locked !== 'boolean' ||
    typeof sourceUnavailable !== 'boolean' ||
    typeof allowsWording !== 'boolean'
  )
    return invalid();
  const key = target['key']['value'];
  let binding: DraftField['source'] = null;
  if (source !== null) {
    if (
      !object(source) ||
      !version(source['version']) ||
      !object(source['field']) ||
      !object(source['field']['record']) ||
      !guid(source['field']['record']['value']) ||
      source['field']['record']['workspace'] !== workspace ||
      !object(source['field']['key']) ||
      source['field']['key']['value'] !== key
    )
      return invalid();
    binding = { record: source['field']['record']['value'], version: source['version'] };
  }
  let comparison: DraftField['review'] = null;
  if (review !== null) {
    if (
      !binding ||
      !object(review) ||
      !version(review['version']) ||
      review['version'] <= binding.version ||
      typeof review['text'] !== 'string'
    )
      return invalid();
    comparison = { version: review['version'], text: review['text'] };
  }
  return {
    item: target['item']['value'],
    key,
    source: binding,
    base: baseText,
    replacement,
    hidden,
    locked,
    unavailable: sourceUnavailable,
    allowsWording,
    review: comparison,
  };
}

function page(value: unknown) {
  if (!object(value) || !Array.isArray(value['drafts'])) return invalid();
  const drafts = value['drafts'].map(summary);
  const next = value['next'];
  if (next !== null && (!guid(next) || drafts.at(-1)?.id !== next)) return invalid();
  return { drafts, next };
}

export function listDrafts(account: Account, workspace: string) {
  return account.drafts(workspace).pipe(
    map(page),
    expand(({ next }) =>
      next ? account.drafts(workspace, undefined, next).pipe(map(page)) : EMPTY,
    ),
    reduce((drafts, response) => {
      for (const draft of response.drafts) {
        if (drafts.has(draft.id)) return invalid();
        drafts.set(draft.id, draft);
      }
      return drafts;
    }, new Map<string, DraftSummary>()),
    map((drafts) => [...drafts.values()].sort((a, b) => b.created.localeCompare(a.created))),
  );
}

export function addSampleResumes(account: Account, workspace: string) {
  return account.addSampleResumes(workspace).pipe(
    map(page),
    map(({ drafts, next }) => {
      if (
        next !== null ||
        !drafts.length ||
        new Set(drafts.map((draft) => draft.id)).size !== drafts.length
      )
        return invalid();
      return drafts;
    }),
  );
}

export function readDraft(account: Account, workspace: string, id: string) {
  return account.drafts(workspace, id).pipe(
    map((value): DraftSnapshot => {
      if (!object(value) || !Array.isArray(value['fields']) || !object(value['preferences']))
        return invalid();
      const draft = summary(value['draft']);
      if (draft.id !== id) return invalid();
      const fields = value['fields'].map((raw) => field(raw, workspace, id));
      if (
        new Set(fields.map((item) => JSON.stringify([item.item, item.key]))).size !== fields.length
      )
        return invalid();
      const { pinned, preferred, excluded } = value['preferences'];
      return {
        draft,
        content: {
          fields,
          order: [...new Set(fields.map((item) => item.item))],
          preferences: { pinned: ids(pinned), preferred: ids(preferred), excluded: ids(excluded) },
        },
      };
    }),
  );
}

export function createDraft(
  account: Account,
  workspace: string,
  request: CreateDraft & { requestId: string },
) {
  return account
    .changeDraft(workspace, request)
    .pipe(map((value) => confirmed(value, request.requestId, 1)));
}

export function forkDraft(
  account: Account,
  workspace: string,
  draft: string,
  request: { requestId: string; title: string; expectedVersion: number },
) {
  return account
    .changeDraft(workspace, request, { draft, action: 'fork' })
    .pipe(map((value) => confirmed(value, request.requestId, 1)));
}

export function editDraft(account: Account, workspace: string, draft: string, request: EditDraft) {
  return account
    .changeDraft(workspace, request, { draft, action: 'commands' })
    .pipe(map((value) => confirmed(value, draft, request.expectedVersion + 1)));
}

function confirmed(value: unknown, id: string, next: number) {
  const saved = reference(value);
  return saved.id === id && saved.version === next ? saved : invalid();
}
