import type { Account } from 'core';
import { isResumeDocument, type ResumeDocument } from 'resume-components';
import { map } from 'rxjs';
import { guid, object } from '../profile-forms/storage';

export type Paper = 0 | 1;

export interface Revision {
  readonly id: string;
  readonly draft: string;
  readonly number: number;
  readonly draftVersion: number;
  readonly designVersion: number;
  readonly created: string;
}

export interface ManualApproval {
  readonly item: string;
  readonly field: string;
}

interface Diagnostic {
  readonly code: string;
  readonly field?: {
    readonly item: { readonly value: string };
    readonly key: { readonly value: string };
  } | null;
}

export interface Review {
  readonly reference: { draft: string; draftVersion: number; version: number };
  readonly recipient: { document: ResumeDocument } | null;
  readonly approval: string | null;
  readonly error: string | null;
  readonly diagnostics: readonly Diagnostic[];
}

export interface Share {
  readonly id: string;
  readonly revision: string;
  readonly sharePath: string;
  readonly expiresAt: string;
  readonly revokedAt: string | null;
  readonly pdfReady: boolean;
}

export interface ShareRequest {
  readonly requestId: string;
  readonly revision: string;
  readonly expiresAt: string;
  readonly privateExport: boolean;
  readonly allowPdfDownload?: boolean;
}

export interface FreezeRequest {
  readonly requestId: string;
  readonly expectedDraftVersion: number;
  readonly expectedDesignVersion: number;
  readonly approval: string;
  readonly paper: Paper;
  readonly approvedManual?: readonly ManualApproval[];
}

function version(value: unknown): value is number {
  return typeof value === 'number' && Number.isSafeInteger(value) && value > 0;
}

function date(value: unknown): value is string {
  return typeof value === 'string' && Number.isFinite(Date.parse(value));
}

function bundle(value: unknown): value is { document: ResumeDocument } {
  return object(value) && value['formatVersion'] === 1 && isResumeDocument(value['document']);
}

function diagnostic(value: unknown): value is Diagnostic {
  if (!object(value) || typeof value['code'] !== 'string') return false;
  const field = value['field'];
  return (
    field == null ||
    (object(field) &&
      object(field['item']) &&
      guid(field['item']['value']) &&
      object(field['key']) &&
      typeof field['key']['value'] === 'string')
  );
}

function review(value: unknown): value is Review {
  if (!object(value) || !object(value['reference'])) return false;
  const reference = value['reference'];
  return (
    guid(reference['draft']) &&
    version(reference['draftVersion']) &&
    version(reference['version']) &&
    (value['recipient'] === null || bundle(value['recipient'])) &&
    (value['approval'] === null ||
      (typeof value['approval'] === 'string' && /^[0-9A-F]{64}$/.test(value['approval']))) &&
    (value['error'] === null || typeof value['error'] === 'string') &&
    Array.isArray(value['diagnostics']) &&
    value['diagnostics'].every(diagnostic)
  );
}

function revision(value: unknown): value is Revision {
  return (
    object(value) &&
    guid(value['id']) &&
    guid(value['draft']) &&
    version(value['number']) &&
    version(value['draftVersion']) &&
    version(value['designVersion']) &&
    date(value['created'])
  );
}

function share(value: unknown): value is Share {
  return (
    object(value) &&
    guid(value['id']) &&
    guid(value['revision']) &&
    typeof value['sharePath'] === 'string' &&
    /^(?:\/r\/[a-f0-9]{64})?$/.test(value['sharePath']) &&
    date(value['expiresAt']) &&
    (value['revokedAt'] === null || date(value['revokedAt'])) &&
    typeof value['pdfReady'] === 'boolean'
  );
}

function list<T>(entry: (value: unknown) => value is T) {
  return (value: unknown): value is readonly T[] => Array.isArray(value) && value.every(entry);
}

function read<T>(accept: (value: unknown) => value is T) {
  return map((value: unknown): T => {
    if (!accept(value)) throw new Error('Unexpected review and sharing response');
    return value;
  });
}

export interface Homepage {
  readonly publicationId: string | null;
  readonly revisionId: string | null;
}

function homepage(value: unknown): value is Homepage {
  return (
    object(value) &&
    (value['publicationId'] === null || guid(value['publicationId'])) &&
    (value['revisionId'] === null || guid(value['revisionId']))
  );
}

export function reviewApi(account: Account, workspace: string, draft: string) {
  const draftRevision = (value: unknown): value is Revision =>
    revision(value) && value.draft === draft;
  const selectedShare =
    (id: string) =>
    (value: unknown): value is Share =>
      share(value) && value.revision === id;
  return {
    homepage: () => account.reviewSharing(workspace, draft, 'homepage').pipe(read(homepage)),
    publish: (id: string, expectedPublication: string | null) =>
      account
        .reviewSharing(workspace, draft, 'publish-homepage', id, { expectedPublication })
        .pipe(
          read(
            (value): value is Homepage =>
              homepage(value) && value.revisionId === id && !!value.publicationId,
          ),
        ),
    review: (paper: Paper, approvedManual: readonly ManualApproval[]) =>
      account
        .reviewSharing(workspace, draft, 'review', undefined, { paper, approvedManual })
        .pipe(read((value): value is Review => review(value) && value.reference.draft === draft)),
    freeze: (request: FreezeRequest) =>
      account
        .reviewSharing(workspace, draft, 'freeze', undefined, request)
        .pipe(read(draftRevision)),
    history: (before?: number) =>
      account
        .reviewSharing(workspace, draft, 'history', undefined, undefined, before)
        .pipe(read(list(draftRevision))),
    revision: (id: string) =>
      account.reviewSharing(workspace, draft, 'revision', id).pipe(
        read(bundle),
        map((value) => value.document),
      ),
    shares: (id: string, after?: string) =>
      account
        .reviewSharing(workspace, draft, 'shares', id, undefined, undefined, after)
        .pipe(read(list(selectedShare(id)))),
    create: (request: ShareRequest) =>
      account
        .reviewSharing(workspace, draft, 'create-share', undefined, request)
        .pipe(
          read(
            (value): value is Share =>
              share(value) &&
              value.revision === request.revision &&
              (value.sharePath === '') === request.privateExport,
          ),
        ),
    render: (id: string) => account.reviewSharing(workspace, draft, 'render', id),
    withdraw: (target: Share) =>
      account
        .reviewSharing(workspace, draft, 'withdraw', target.id)
        .pipe(
          read(
            (value): value is Share =>
              share(value) && value.id === target.id && value.revision === target.revision,
          ),
        ),
    ownerPdf: (id: string) => '/v1/workspaces/' + workspace + '/distributions/' + id + '/pdf',
  };
}
