import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { computed, inject, Service, signal } from '@angular/core';
import {
  type Observable,
  catchError,
  defer,
  map,
  of,
  Subject,
  switchMap,
  takeUntil,
  tap,
  throwError,
  timeout,
} from 'rxjs';

const requestTimeoutMs = 20_000;
// The PDF broker allows 75 seconds for staging. Leave time for transport and activation.
const renderTimeoutMs = 90_000;

export type WorkspaceRole = string;
export interface CustomRole {
  name: string;
  rights: string[];
  version: string;
}
export interface Assignment {
  email: string;
  draft: string;
  role: string;
}
export interface PermissionPanel {
  roles: CustomRole[];
  assignments: Assignment[];
  history: {
    actor: string;
    subject: string;
    action: string;
    before: string | null;
    after: string | null;
    at: string;
  }[];
}
interface AccessMap {
  rights: string[];
  overrides: Record<string, string[]>;
}
function strings(value: unknown): value is string[] {
  return Array.isArray(value) && value.every((v) => typeof v === 'string');
}
function accessMap(value: unknown): value is AccessMap {
  return (
    object(value) &&
    strings(value['rights']) &&
    object(value['overrides']) &&
    Object.values(value['overrides']).every(strings)
  );
}
function siteRights(value: unknown) {
  return strings(value)
    ? value.filter((r) => ['Directory', 'Audit', 'ManageUsers'].includes(r))
    : [];
}

export interface WorkspaceInfo {
  id: string;
  name: string;
  role: WorkspaceRole;
  owned: boolean;
  access?: AccessMap;
  canPublish?: boolean;
  canDelete?: boolean;
}
export interface WorkspaceMember {
  email: string;
  role: WorkspaceRole;
  fixed: boolean;
}
export interface SavedVersion {
  id: string;
  draft: string;
  title: string;
  name?: string | null;
  number: number;
  draftVersion: number;
  designVersion: number;
  created: string;
  published: boolean;
  activeLinks: number;
  links: number;
}
function workspaceRole(value: unknown): value is WorkspaceRole {
  return typeof value === 'string' && !!value.trim() && value.length <= 48;
}
function space(value: unknown): value is WorkspaceInfo {
  return (
    object(value) &&
    id(value['id']) &&
    typeof value['name'] === 'string' &&
    workspaceRole(value['role']) &&
    (value['access'] === undefined || accessMap(value['access'])) &&
    typeof value['owned'] === 'boolean' &&
    (value['canDelete'] === undefined || typeof value['canDelete'] === 'boolean') &&
    (value['canPublish'] === undefined || typeof value['canPublish'] === 'boolean')
  );
}
function version(value: unknown): value is SavedVersion {
  return (
    object(value) &&
    id(value['id']) &&
    id(value['draft']) &&
    typeof value['title'] === 'string' &&
    (value['name'] == null || typeof value['name'] === 'string') &&
    typeof value['created'] === 'string' &&
    Number.isFinite(Date.parse(value['created'])) &&
    typeof value['published'] === 'boolean' &&
    ['number', 'draftVersion', 'designVersion', 'activeLinks', 'links'].every((key) =>
      Number.isSafeInteger(value[key]),
    )
  );
}

export type Destination = 'admin' | 'users' | 'editor';
export type AuthAction =
  'login' | 'logout' | 'register' | 'verify-email' | 'forgot-password' | 'reset-password';
export type Role = 'User' | 'Admin';
export interface Member {
  id: string;
  email?: string | null;
  roles: Role[];
  emailConfirmed: boolean;
  locked: boolean;
  demo?: boolean;
}
export interface Defaults {
  paper: 'a4' | 'letter';
  orientation: 'portrait' | 'landscape';
  version: number;
}
export interface SaveDefaults extends Defaults {
  key: string;
  workspace: string;
}

type State =
  | { page: 'checking' | 'login' | 'forbidden' | 'denied' }
  | { page: Destination; id: string; roles: Role[] };

function object(value: unknown): value is Record<string, unknown> {
  return !!value && typeof value === 'object' && !Array.isArray(value);
}
function id(value: unknown): value is string {
  return typeof value === 'string' && /^[a-zA-Z0-9_-]{1,64}$/.test(value);
}
function roles(value: unknown): value is Role[] {
  return Array.isArray(value) && value.every((role) => role === 'User' || role === 'Admin');
}
function member(value: unknown): value is Member {
  return (
    object(value) &&
    id(value['id']) &&
    (value['email'] == null || typeof value['email'] === 'string') &&
    roles(value['roles']) &&
    typeof value['emailConfirmed'] === 'boolean' &&
    (value['demo'] === undefined || typeof value['demo'] === 'boolean') &&
    typeof value['locked'] === 'boolean'
  );
}
function defaults(value: unknown): value is Defaults {
  return (
    object(value) &&
    (value['paper'] === 'a4' || value['paper'] === 'letter') &&
    (value['orientation'] === 'portrait' || value['orientation'] === 'landscape') &&
    typeof value['version'] === 'number' &&
    Number.isSafeInteger(value['version']) &&
    value['version'] >= 0
  );
}

/** Cookie and antiforgery boundary for the owner application only. */
@Service()
export class Account {
  private readonly http = inject(HttpClient);
  private readonly state = signal<State>({ page: 'checking' });
  readonly session = this.state.asReadonly();
  private readonly delegated = signal<string[]>([]);
  readonly siteAdmin = computed(() => {
    const state = this.session();
    return 'roles' in state && state.roles.includes('Admin');
  });
  hasSite(right?: string) {
    return (
      this.siteAdmin() || (right ? this.delegated().includes(right) : this.delegated().length > 0)
    );
  }
  private readonly stop = new Subject<void>();
  private readonly superseded = new Subject<void>();
  private destination: Destination = 'editor';

  private lock(page: 'checking' | 'login' | 'forbidden' | 'denied') {
    this.delegated.set([]);
    this.state.set({ page });
    this.stop.next();
  }

  /** Invalidate outstanding checks before a logout or history suspension. */
  suspend() {
    this.superseded.next();
    this.lock('checking');
  }

  check(target = this.destination) {
    this.destination = target;
    this.suspend();
    const scope = target === 'editor' ? 'editor' : 'admin';
    return this.readSession(scope).pipe(
      timeout(15000),
      map((data) => {
        if (
          !object(data) ||
          !id(data['userId']) ||
          !roles(data['roles']) ||
          (!data['roles'].includes(scope === 'editor' ? 'User' : 'Admin') &&
            !(
              scope === 'admin' &&
              data['roles'].includes('User') &&
              siteRights(data['siteRights']).length
            ))
        )
          throw new Error('Invalid session');
        this.delegated.set(siteRights(data['siteRights']));
        this.state.set({ page: target, id: data['userId'], roles: data['roles'] });
        return true;
      }),
      catchError((error) => {
        this.lock(error.status === 401 ? 'login' : error.status === 403 ? 'forbidden' : 'denied');
        return of(false);
      }),
      takeUntil(this.superseded),
    );
  }

  private readSession(scope?: 'editor' | 'admin') {
    const session = this.http.get<unknown>('/v1/auth/session');
    if (!scope) return session;
    return this.http.get('/v1/access/' + scope, { observe: 'response', responseType: 'text' }).pipe(
      switchMap((response) => {
        if (response.status !== 204) throw new Error('Invalid access response');
        return session;
      }),
    );
  }

  /** On tab return, recheck the route without interrupting an active save. */
  heartbeat(verifyAccess = false) {
    const current = this.state();
    if (!('id' in current)) return of(null);
    const active = this.activeSpace();
    const scope = current.page === 'editor' ? 'editor' : 'admin';
    return this.readSession(verifyAccess ? scope : undefined).pipe(
      switchMap((session) => {
        if (current.page !== 'editor' || !active || active.owned) return of(session);
        // Revoke the open view when the user loses membership or their role changes.
        return this.http.get<unknown>('/v1/workspaces/current').pipe(
          map((data) => {
            if (
              !object(data) ||
              !Array.isArray(data['spaces']) ||
              !data['spaces'].some(
                (item) =>
                  space(item) &&
                  item.id === active.id &&
                  item.role === active.role &&
                  JSON.stringify(item.access) === JSON.stringify(active.access),
              )
            )
              return null;
            return session;
          }),
        );
      }),
      timeout(15000),
      takeUntil(this.stop),
      tap((data) => {
        if (
          !object(data) ||
          data['userId'] !== current.id ||
          !roles(data['roles']) ||
          JSON.stringify(siteRights(data['siteRights'])) !== JSON.stringify(this.delegated()) ||
          (!data['roles'].includes(current.page === 'editor' ? 'User' : 'Admin') &&
            !(
              current.page !== 'editor' &&
              data['roles'].includes('User') &&
              this.delegated().length
            )) ||
          (verifyAccess && current.roles.includes('Admin') && !data['roles'].includes('Admin'))
        )
          this.lock('forbidden');
      }),
      catchError((error) => {
        this.lock(error.status === 401 ? 'login' : error.status === 403 ? 'forbidden' : 'denied');
        return of(null);
      }),
    );
  }

  private write(method: 'POST' | 'PUT' | 'DELETE', url: string, body: unknown) {
    return this.http.get<unknown>('/v1/auth/csrf').pipe(
      switchMap((data) => {
        if (!object(data) || typeof data['token'] !== 'string' || !data['token'])
          throw new Error('Missing security token');
        return this.http.request<unknown>(method, url, {
          body,
          headers: { 'X-CSRF-TOKEN': data['token'] },
          observe: 'response',
        });
      }),
    );
  }

  authenticate(action: AuthAction, body: Record<string, string>) {
    return this.write('POST', '/v1/auth/' + action, body).pipe(
      timeout(requestTimeoutMs),
      map((response) => {
        const expected = action === 'register' || action === 'forgot-password' ? 202 : 204;
        if (response.status !== expected) throw new Error('Unexpected account response');
      }),
    );
  }

  private protect<T>(
    scope: 'editor' | 'users',
    request: () => Observable<T>,
    timeoutMs = requestTimeoutMs,
  ) {
    return defer(() =>
      this.state().page === scope ? request() : throwError(() => new Error('Access required')),
    ).pipe(
      timeout(timeoutMs),
      takeUntil(this.stop),
      tap({
        error: (error: unknown) => {
          if (error instanceof HttpErrorResponse && (error.status === 401 || error.status === 403))
            this.lock(error.status === 401 ? 'login' : 'forbidden');
        },
      }),
    );
  }

  users() {
    return this.protect('users', () =>
      this.http.get<unknown>('/v1/admin/users').pipe(
        map((data) => {
          if (!Array.isArray(data) || !data.every(member)) throw new Error('Invalid account list');
          return data;
        }),
      ),
    );
  }

  changeRole(user: Member, role: Role) {
    return this.protect('users', () =>
      this.write(
        user.roles.includes(role) ? 'DELETE' : 'PUT',
        '/v1/admin/users/' + user.id + '/roles/' + role,
        {},
      ).pipe(
        map((response) => {
          if (response.status !== 204) throw new Error('Role change unconfirmed');
        }),
      ),
    );
  }

  readonly spaces = signal<readonly WorkspaceInfo[]>([]);
  readonly directoryOpen = signal(false);
  readonly missingSpace = signal(false);
  readonly activeSpace = signal<WorkspaceInfo | undefined>(undefined);
  private allows(right: string, draft?: string) {
    const space = this.activeSpace();
    const access = space?.access;
    if (access) return ((draft && access.overrides[draft]) || access.rights).includes(right);
    return (
      !space ||
      space.role === 'Admin' ||
      (right === 'Approve' ? space.role === 'Reviewer' : space.role === 'Editor')
    );
  }
  canEdit(draft?: string) {
    return this.allows('Edit', draft);
  }
  canApprove(draft?: string) {
    return this.allows('Approve', draft);
  }
  canShare(draft?: string) {
    return this.allows('Share', draft);
  }
  readonly hasSharing = computed(
    () =>
      this.canShare() ||
      Object.values(this.activeSpace()?.access?.overrides ?? {}).some((r) => r.includes('Share')),
  );

  private permissionPath(workspace?: string) {
    return (workspace ? this.spacePath(workspace) : '/v1/admin') + '/permissions';
  }

  permissions(workspace?: string) {
    return this.protect(workspace ? 'editor' : 'users', () =>
      this.http.get<PermissionPanel>(this.permissionPath(workspace)).pipe(
        map((panel) => {
          if (
            !Array.isArray(panel?.roles) ||
            !panel.roles.every(
              (r) => workspaceRole(r?.name) && strings(r.rights) && id(r.version),
            ) ||
            !Array.isArray(panel.assignments) ||
            !panel.assignments.every(
              (a) => typeof a?.email === 'string' && id(a.draft) && workspaceRole(a.role),
            ) ||
            !Array.isArray(panel.history) ||
            !panel.history.every(
              (h) =>
                typeof h?.actor === 'string' &&
                typeof h.subject === 'string' &&
                typeof h.action === 'string' &&
                Number.isFinite(Date.parse(h.at)),
            )
          )
            throw new Error('Invalid permissions');
          return panel;
        }),
      ),
    );
  }
  savePermissions(workspace: string | undefined, section: 'roles' | 'assignments', body: object) {
    return this.protect(workspace ? 'editor' : 'users', () =>
      this.write('PUT', this.permissionPath(workspace) + '/' + section, body).pipe(
        map((response) => {
          if (response.status !== 204) throw new Error('Unconfirmed permission change');
        }),
      ),
    );
  }

  workspace() {
    return this.protect('editor', () =>
      this.http.get<unknown>('/v1/workspaces/current').pipe(
        map((data) => {
          if (!object(data) || !id(data['id'])) throw new Error('Invalid workspace');
          const spaces = data['spaces'] ?? [];
          if (!Array.isArray(spaces) || !spaces.every(space)) throw new Error('Invalid directory');
          const query = new URLSearchParams(location.search);
          const requested = query.get('workspace');
          const active = spaces.find((item) => item.id === (requested ?? data['id']));
          this.missingSpace.set(!!requested && !active);
          this.directoryOpen.set(query.get('view') === 'workspaces' || this.missingSpace());
          this.spaces.set(spaces);
          this.activeSpace.set(active);
          return active?.id ?? data['id'];
        }),
      ),
    );
  }

  createSpace(name: string) {
    return this.protect('editor', () =>
      this.write('POST', '/v1/workspaces', { name }).pipe(
        map(({ body }) => {
          if (!space(body)) throw new Error('Invalid workspace');
          return body;
        }),
      ),
    );
  }

  updateSpace(space: WorkspaceInfo, name: string | null) {
    return this.protect('editor', () =>
      this.write(name === null ? 'DELETE' : 'PUT', this.spacePath(space.id), {
        expectedName: space.name,
        ...(name === null ? {} : { name }),
      }).pipe(
        map(({ status }) => {
          if (status !== 204) throw new Error('Workspace update not confirmed');
          if (name !== null) {
            const updated = { ...space, name };
            this.spaces.update((items) =>
              items.map((item) => (item.id === space.id ? updated : item)),
            );
            if (this.activeSpace()?.id === space.id) this.activeSpace.set(updated);
          }
        }),
      ),
    );
  }

  members(workspace: string) {
    return this.protect('editor', () =>
      this.http.get<unknown>(this.spacePath(workspace) + '/members').pipe(
        map((data) => {
          if (
            !Array.isArray(data) ||
            !data.every(
              (m): m is WorkspaceMember =>
                object(m) &&
                typeof m['email'] === 'string' &&
                workspaceRole(m['role']) &&
                typeof m['fixed'] === 'boolean',
            )
          )
            throw new Error('Invalid members');
          return data;
        }),
      ),
    );
  }

  changeMember(workspace: string, email: string, role: string | null, expectedRole: string | null) {
    return this.protect('editor', () =>
      this.write('POST', this.spacePath(workspace) + '/members', {
        email,
        role,
        expectedRole,
      }).pipe(
        map((result) => {
          if (result.status !== 204) throw new Error('Membership not confirmed');
        }),
      ),
    );
  }

  versions(workspace: string, sharing: boolean, after?: string) {
    return this.protect('editor', () =>
      this.http
        .get<unknown>(this.spacePath(workspace) + '/library', {
          params: { sharing, ...(after ? { after } : {}) },
        })
        .pipe(
          map((data) => {
            if (!Array.isArray(data) || !data.every(version))
              throw new Error('Invalid revision list');
            return data;
          }),
        ),
    );
  }

  restoreVersion(workspace: string, revision: SavedVersion, title: string, requestId: string) {
    return this.protect('editor', () =>
      this.write(
        'POST',
        this.draftPath(workspace, revision.draft) + '/revisions/' + revision.id + '/restore',
        { title, requestId },
      ).pipe(
        map(({ body }) => {
          if (!object(body) || !id(body['id'])) throw new Error('Restore not confirmed');
          return body['id'];
        }),
      ),
    );
  }

  private spacePath(workspace: string) {
    if (!id(workspace)) throw new Error('Invalid workspace');
    return '/v1/workspaces/' + workspace;
  }
  context(
    workspace: string,
    resource: 'jobs' | 'evidence' | 'vocabulary' | 'preview-undo',
    key?: string,
  ) {
    return this.protect('editor', () => {
      if (!id(workspace) || (key !== undefined && !id(key))) throw new Error('Invalid context');
      return this.http.get<unknown>(
        '/v1/workspaces/' + workspace + '/context/' + resource + (key ? '/' + key : ''),
      );
    });
  }

  contextJobs(workspace: string, after: string) {
    return this.protect('editor', () => {
      if (!id(workspace) || !id(after)) throw new Error('Invalid cursor');
      return this.http.get<unknown>('/v1/workspaces/' + workspace + '/context/jobs', {
        params: { after },
      });
    });
  }

  changeContext(
    workspace: string,
    resource: 'jobs' | 'evidence' | 'preview' | 'apply' | 'undo',
    body: unknown,
  ) {
    return this.protect('editor', () => {
      if (!id(workspace)) throw new Error('Invalid workspace');
      return this.write('POST', '/v1/workspaces/' + workspace + '/context/' + resource, body).pipe(
        map((response) => response.body),
      );
    });
  }

  drafts(workspace: string, draft?: string, after?: string) {
    return this.protect('editor', () =>
      this.http.get<unknown>(this.draftPath(workspace, draft), { params: after ? { after } : {} }),
    );
  }

  changeDraft(
    workspace: string,
    body: unknown,
    target?: { draft: string; action: 'fork' | 'commands' },
  ) {
    return this.protect('editor', () => {
      const path = this.draftPath(workspace, target?.draft);
      return this.write('POST', target ? path + '/' + target.action : path, body).pipe(
        map((response) => response.body),
      );
    });
  }

  tailor(
    workspace: string,
    target:
      | { job: string; action: 'requirements' }
      | { draft: string; action: 'evidence/search' | 'suggestions' }
      | { draft: string; proposal: string; action: 'decision' },
    body: unknown,
  ) {
    return this.protect('editor', () => {
      let path: string;
      if ('job' in target) {
        if (!id(workspace) || !id(target.job)) throw new Error('Invalid job');
        path = '/v1/workspaces/' + workspace + '/context/jobs/' + target.job + '/requirements';
      } else {
        const draft = this.draftPath(workspace, target.draft);
        if ('proposal' in target) {
          if (!id(target.proposal)) throw new Error('Invalid suggestion');
          path = draft + '/suggestions/' + target.proposal + '/decision';
        } else {
          path = draft + '/' + target.action;
        }
      }
      return this.write('POST', path, body).pipe(map((response) => response.body));
    });
  }

  addSampleResumes(workspace: string) {
    return this.protect('editor', () =>
      this.write('POST', this.draftPath(workspace) + '/sample', {}).pipe(
        map((response) => response.body),
      ),
    );
  }

  studio(
    workspace: string,
    route:
      | 'library'
      | 'draft'
      | 'preview'
      | 'layout'
      | 'template'
      | 'theme'
      | 'component'
      | 'design'
      | 'cover',
    ids: { draft?: string; asset?: string; version?: number } = {},
    body?: unknown,
  ) {
    return this.protect('editor', () => {
      const base = '/v1/workspaces/' + workspace;
      if (
        !id(workspace) ||
        (ids.draft !== undefined && !id(ids.draft)) ||
        (ids.asset !== undefined && !id(ids.asset)) ||
        (ids.version !== undefined && (!Number.isSafeInteger(ids.version) || ids.version <= 0))
      ) {
        throw new Error('Invalid design resource');
      }
      const studio = base + '/design-studio';
      const draft = studio + '/drafts/' + ids.draft;
      const paths = {
        library: studio + '/library',
        draft,
        preview: draft + '/preview',
        layout: draft + '/layout',
        template: draft + '/templates/' + ids.asset,
        theme: studio + '/themes/' + ids.asset,
        component:
          base + '/designs/' + ids.asset + '/versions' + (ids.version ? '/' + ids.version : ''),
        design: base + '/resumes/' + ids.draft + '/design',
        cover: this.draftPath(workspace, ids.draft) + '/design/cover',
      };
      return body === undefined
        ? this.http.get<unknown>(paths[route])
        : this.write('POST', paths[route], body).pipe(map((response) => response.body));
    });
  }

  measurementPolicy() {
    return this.protect('editor', () => this.http.get<unknown>('/v1/measurement-policy'));
  }

  reviewSharing(
    workspace: string,
    draft: string,
    route:
      | 'review'
      | 'homepage'
      | 'publish-homepage'
      | 'freeze'
      | 'rename-revision'
      | 'history'
      | 'revision'
      | 'shares'
      | 'create-share'
      | 'render'
      | 'withdraw',
    resource?: string,
    body?: unknown,
    before?: number,
    after?: string,
  ) {
    return this.protect(
      'editor',
      () => {
        const revisions = this.draftPath(workspace, draft) + '/revisions';
        const shares = '/v1/workspaces/' + workspace + '/distributions';
        if (resource !== undefined && !id(resource)) throw new Error('Invalid delivery resource');
        switch (route) {
          case 'review':
            return this.write('POST', revisions + '/review', body).pipe(
              map((response) => response.body),
            );
          case 'homepage':
            return this.http.get<unknown>(revisions + '/homepage');
          case 'publish-homepage':
            return this.write('POST', revisions + '/' + resource + '/homepage', body).pipe(
              map((response) => response.body),
            );
          case 'rename-revision':
            return this.write('POST', revisions + '/' + resource + '/name', body).pipe(
              map((response) => response.body),
            );
          case 'freeze':
            return this.write('POST', revisions, body).pipe(map((response) => response.body));
          case 'history':
            return this.http.get<unknown>(revisions, { params: before ? { before } : {} });
          case 'revision':
            return this.http.get<unknown>(revisions + '/' + resource + '/recipient');
          case 'shares':
            if (after !== undefined && !id(after)) throw new Error('Invalid share cursor');
            return this.http.get<unknown>(shares, {
              params: { revision: resource ?? '', ...(after ? { after } : {}) },
            });
          case 'create-share':
            return this.write('POST', shares, body).pipe(map((response) => response.body));
          case 'render':
            return this.write('POST', shares + '/' + resource + '/pdf', {}).pipe(
              map((response) => response.body),
            );
          case 'withdraw':
            return this.write('DELETE', shares + '/' + resource, null).pipe(
              map((response) => response.body),
            );
        }
      },
      route === 'render' ? renderTimeoutMs : requestTimeoutMs,
    );
  }

  engagementReport(
    workspace: string,
    revision: string,
    filters: {
      readonly from: string;
      readonly until: string;
      readonly timeZone: string;
      readonly distribution?: string;
      readonly occurrence?: string;
      readonly linkClassification?: string;
    },
  ) {
    return this.protect('editor', () => {
      if (
        !id(workspace) ||
        !id(revision) ||
        (filters.distribution !== undefined && !id(filters.distribution)) ||
        (filters.occurrence !== undefined && (!filters.distribution || !id(filters.occurrence)))
      ) {
        throw new Error('Invalid engagement report resource');
      }
      return this.http.get<unknown>(
        '/v1/workspaces/' + workspace + '/revisions/' + revision + '/engagement',
        { params: { ...filters } },
      );
    });
  }

  deliveryControls(
    workspace: string,
    distribution: string,
    route: 'measurement' | 'disable-measurement' | 'links' | 'disable-link',
    occurrence?: string,
  ) {
    return this.protect('editor', () => {
      if (!id(workspace) || !id(distribution)) throw new Error('Invalid delivery resource');
      const path = '/v1/workspaces/' + workspace + '/distributions/' + distribution;
      switch (route) {
        case 'measurement':
          return this.http.get<unknown>(path + '/measurement');
        case 'links':
          return this.http.get<unknown>(path + '/links');
        case 'disable-measurement':
          return this.write('DELETE', path + '/measurement', null).pipe(
            map((response) => response.body),
          );
        case 'disable-link':
          if (!id(occurrence)) throw new Error('Invalid link occurrence');
          return this.write('DELETE', path + '/links/' + occurrence, null);
      }
    });
  }

  private draftPath(workspace: string, draft?: string) {
    if (!id(workspace) || (draft !== undefined && !id(draft)))
      throw new Error('Invalid draft path');
    return '/v1/workspaces/' + workspace + '/resumes' + (draft ? '/' + draft : '');
  }

  profilePage(workspace: string, after?: string) {
    return this.protect('editor', () => {
      const session = this.session();
      if (session.page !== 'editor' || !id(workspace)) throw new Error('Access required');
      return this.http
        .get<unknown>('/v1/workspaces/' + workspace + '/profile', {
          params: after ? { after } : {},
        })
        .pipe(
          map((data) => {
            if (
              !object(data) ||
              data['ownerId'] !== session.id ||
              !Array.isArray(data['entries']) ||
              !(data['next'] === null || id(data['next']))
            )
              throw new Error('Invalid profile page');
            return { entries: data['entries'] as unknown[], next: data['next'] };
          }),
        );
    });
  }

  saveProfile(workspace: string, edit: { id: string; expectedVersion: number; requestId: string }) {
    return this.protect('editor', () => {
      if (!id(workspace)) throw new Error('Invalid workspace');
      return this.write('POST', '/v1/workspaces/' + workspace + '/profile', edit).pipe(
        map(({ body }) => {
          if (
            !object(body) ||
            body['id'] !== edit.id ||
            body['version'] !== edit.expectedVersion + 1
          )
            throw new Error('Unconfirmed save');
          return edit.expectedVersion + 1;
        }),
      );
    });
  }

  settings() {
    return this.protect('editor', () =>
      this.workspace().pipe(
        switchMap((workspace) => {
          return this.http.get<unknown>('/v1/workspaces/' + workspace + '/print-defaults').pipe(
            map((result) => {
              if (!defaults(result)) throw new Error('Invalid print settings');
              return {
                workspace,
                paper: result.paper,
                orientation: result.orientation,
                version: result.version,
              };
            }),
          );
        }),
      ),
    );
  }

  save(edit: SaveDefaults) {
    return this.protect('editor', () =>
      this.write('POST', '/v1/workspaces/' + edit.workspace + '/print-defaults', {
        key: edit.key,
        expectedVersion: edit.version,
        changes: [
          { field: 'paper', value: edit.paper },
          { field: 'orientation', value: edit.orientation },
        ],
      }).pipe(
        map(({ body }) => {
          if (
            !object(body) ||
            !id(body['id']) ||
            body['workspace'] !== edit.workspace ||
            body['version'] !== edit.version + 1
          )
            throw new Error('Unconfirmed save');
          return edit.version + 1;
        }),
      ),
    );
  }
}
