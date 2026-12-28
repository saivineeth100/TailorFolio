import type { Account } from 'core';
import { map } from 'rxjs';
import type { DraftField } from '../fork-editor/draft-api';
import { guid, object } from '../profile-forms/storage';

const priorities = ['Required', 'Preferred'] as const;
export const settings = [
  ['Any', 'Any evidence'],
  ['Work', 'Work'],
  ['HandsOn', 'Hands-on experience'],
  ['Coursework', 'Coursework'],
  ['Credential', 'Credential'],
  ['CurrentCredential', 'Current credential'],
] as const;
const statuses = ['Unassessed', 'Supported', 'Related', 'NeedsConfirmation', 'Missing'] as const;
const credentialStates = [
  'Unknown',
  'Future',
  'Uncertain',
  'Current',
  'NonExpiring',
  'Expired',
] as const;
const proposalStates = ['Pending', 'Accepted', 'Rejected', 'Undone'] as const;

export interface Criterion {
  id: number;
  topic: string;
  priority: (typeof priorities)[number];
  setting: (typeof settings)[number][0];
  needsReview: boolean;
  evidence: (typeof statuses)[number];
}

export interface EvidenceMatch {
  record: string;
  field: string | null;
  status: (typeof statuses)[number];
  reason: string;
  validity: (typeof credentialStates)[number] | null;
}

export interface Assessment {
  criterion: Criterion;
  matches: EvidenceMatch[];
}

export interface Suggestion {
  id: string;
  item: string;
  key: string;
  draftVersion: number;
  state: (typeof proposalStates)[number];
  needsRefresh: boolean;
  sourceText: string | null;
  previousText: string | null;
  text: string | null;
  reason: string | null;
}

export type Decision = 'accept' | 'reject' | 'undo';

function invalid(): never {
  throw new Error('Invalid tailoring response');
}

function integer(value: unknown): value is number {
  return typeof value === 'number' && Number.isSafeInteger(value) && value > 0;
}

function member<T extends string>(options: readonly T[], value: unknown): value is T {
  return options.some((choice) => choice === value);
}

function textOrNull(value: unknown): value is string | null {
  return typeof value === 'string' || value === null;
}

function criterion(raw: unknown): Criterion {
  if (!object(raw)) return invalid();
  const { id, topic, priority, setting, needsReview, evidence } = raw;
  if (
    !integer(id) ||
    typeof topic !== 'string' ||
    !member(priorities, priority) ||
    !settings.some(([choice]) => choice === setting) ||
    typeof needsReview !== 'boolean' ||
    !member(statuses, evidence)
  )
    return invalid();
  const settingValue = settings.find(([choice]) => choice === setting)?.[0];
  if (!settingValue) return invalid();
  return { id, topic, priority, setting: settingValue, needsReview, evidence };
}

function match(raw: unknown): EvidenceMatch {
  if (!object(raw)) return invalid();
  const { record, field, status, reason, validity } = raw;
  if (
    !guid(record) ||
    !textOrNull(field) ||
    !member(statuses, status) ||
    typeof reason !== 'string' ||
    (validity !== null && !member(credentialStates, validity))
  )
    return invalid();
  return { record, field, status, reason, validity };
}

function readSuggestion(raw: unknown, field: DraftField): Suggestion {
  if (!object(raw)) return invalid();
  const {
    id,
    item,
    key,
    draftVersion,
    state,
    needsRefresh,
    sourceText,
    previousText,
    text,
    reason,
  } = raw;
  if (
    !guid(id) ||
    item !== field.item ||
    key !== field.key ||
    !integer(draftVersion) ||
    !member(proposalStates, state) ||
    typeof needsRefresh !== 'boolean' ||
    !textOrNull(sourceText) ||
    !textOrNull(previousText) ||
    !textOrNull(text) ||
    !textOrNull(reason) ||
    (state === 'Pending' && !needsRefresh && (text === null || previousText === null))
  )
    return invalid();
  return {
    id,
    item,
    key,
    draftVersion,
    state,
    needsRefresh,
    sourceText,
    previousText,
    text,
    reason,
  };
}

export function interpret(
  account: Account,
  workspace: string,
  job: string,
  descriptionVersion: number,
) {
  return account
    .tailor(workspace, { job, action: 'requirements' }, { descriptionVersion })
    .pipe(
      map((raw) =>
        object(raw) &&
        raw['applicationId'] === job &&
        raw['descriptionVersion'] === descriptionVersion &&
        Array.isArray(raw['criteria'])
          ? raw['criteria'].map(criterion)
          : invalid(),
      ),
    );
}

export function search(
  account: Account,
  workspace: string,
  draft: string,
  job: string,
  descriptionVersion: number,
  criteria: readonly Criterion[],
  includeRelated: boolean,
) {
  const request = {
    descriptionVersion,
    criteria: criteria.map(({ topic, priority, setting }) => ({ topic, priority, setting })),
    filters: { includeRelated },
  };
  return account.tailor(workspace, { draft, action: 'evidence/search' }, request).pipe(
    map((raw) => {
      if (
        !object(raw) ||
        raw['applicationId'] !== job ||
        raw['descriptionVersion'] !== descriptionVersion ||
        !Array.isArray(raw['assessments'])
      )
        return invalid();
      return raw['assessments'].map((assessment: unknown): Assessment => {
        if (!object(assessment) || !Array.isArray(assessment['matches'])) return invalid();
        return {
          criterion: criterion(assessment['criterion']),
          matches: assessment['matches'].map(match),
        };
      });
    }),
  );
}

export function generate(
  account: Account,
  workspace: string,
  draft: string,
  field: DraftField,
  focus: string,
  requestId: string,
) {
  const { item, key } = field;
  const intent = { focus, style: 'concise', maxWords: 80, language: 'en' };
  return account
    .tailor(workspace, { draft, action: 'suggestions' }, { requestId, item, key, intent })
    .pipe(map((raw) => readSuggestion(raw, field)));
}

export function decide(
  account: Account,
  workspace: string,
  draft: string,
  suggestion: Suggestion,
  request: { requestId: string; expectedDraftVersion: number; action: Decision },
) {
  const { action, expectedDraftVersion } = request;
  const changesWording =
    action === 'accept' || (action === 'undo' && suggestion.state === 'Accepted');
  const version = expectedDraftVersion + Number(changesWording);
  return account
    .tailor(workspace, { draft, proposal: suggestion.id, action: 'decision' }, request)
    .pipe(map((raw) => (object(raw) && raw['draftVersion'] === version ? version : invalid())));
}
