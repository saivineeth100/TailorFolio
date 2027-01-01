import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, input, output, signal, type OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Account, type SavedVersion, type WorkspaceInfo, type WorkspaceMember } from 'core';
import { Permissions } from '../permissions/permissions';
import { forkJoin, finalize, type Observable } from 'rxjs';
import { WorkspaceDialog } from '../workspace-dialog/workspace-dialog';
import { guid } from '../profile-forms/storage';
import { reviewApi, type Revision } from '../review-sharing/review-api';
import { ReviewSharing } from '../review-sharing/review-sharing';
import type { DraftSummary } from '../fork-editor/draft-api';

type Action =
  | { kind: 'Create workspace' | 'Add member' }
  | { kind: 'Rename workspace' | 'Delete workspace'; space: WorkspaceInfo }
  | { kind: 'Edit member' | 'Remove member'; member: WorkspaceMember }
  | { kind: 'Restore as copy'; item: SavedVersion; request: string };

type Page = 'Workspaces' | 'Drafts' | 'Saved resumes' | 'Members' | 'Roles & permissions';

@Component({
  imports: [DatePipe, ReviewSharing, WorkspaceDialog, Permissions],
  selector: 'app-workspace-hub',
  styleUrl: './workspace-hub.scss',
  templateUrl: './workspace-hub.html',
})
export class WorkspaceHub implements OnInit {
  readonly drafts = input.required<readonly DraftSummary[]>();
  readonly restored = output<string>();
  protected readonly account = inject(Account);
  protected readonly space = this.account.activeSpace;
  protected readonly tabs: Page[] = ['Drafts', 'Saved resumes', 'Members', 'Roles & permissions'];
  protected readonly roles = signal(['Viewer', 'Reviewer', 'Editor', 'Admin']);
  protected readonly descriptions = signal<Record<string, string>>({});
  protected readonly roleHint = signal<string>('Viewer');
  protected readonly page = signal<Page>('Drafts');
  protected readonly sharedOnly = signal(false);
  protected readonly library = signal<readonly SavedVersion[]>([]);
  protected readonly members = signal<readonly WorkspaceMember[]>([]);
  protected readonly more = signal(false);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly detail = signal<{
    draft: DraftSummary;
    revision?: Revision;
    startSharing: boolean;
  } | null>(null);
  protected readonly action = signal<Action | null>(null);
  private readonly destroy = inject(DestroyRef);

  ngOnInit() {
    if (this.account.directoryOpen()) return this.show('Workspaces');
    const query = new URLSearchParams(location.search);
    const space = this.space();
    if (query.get('view') !== 'engagement' || !space) return;
    const draft = query.get('draft');
    const number = Number(query.get('number'));
    const unavailable = 'This engagement report is unavailable. Check your access and revision.';
    if (
      !guid(draft) ||
      !this.account.canShare(draft) ||
      !Number.isSafeInteger(number) ||
      number < 1
    ) {
      this.message.set(unavailable);
      return;
    }
    // A refreshed report can point beyond the first page of revision history.
    this.page.set('Saved resumes');
    this.run(
      reviewApi(this.account, space.id, draft).history(number + 1),
      ([revision]) => {
        if (!revision || revision.number !== number || revision.id !== query.get('revision')) {
          this.message.set(unavailable);
          return;
        }
        this.openVersion(revision, true);
      },
      unavailable,
    );
  }

  show(page: Page) {
    if (this.busy()) return;
    this.detail.set(null);
    this.action.set(null);
    this.message.set('');
    this.page.set(page);
    if (page === 'Members') this.loadMembers();
    const space = this.space();
    if (page === 'Roles & permissions' && space) {
      this.members.set([]);
      this.run(
        this.account.members(space.id),
        (rows) => this.members.set(rows),
        'Could not load members. Reopen this tab to retry.',
      );
    }
    if (page === 'Saved resumes') this.filterVersions(this.sharedOnly());
  }

  protected filterVersions(sharedOnly: boolean) {
    if (this.busy()) return;
    this.sharedOnly.set(sharedOnly && this.account.hasSharing());
    this.library.set([]);
    this.more.set(false);
    this.loadVersions();
  }

  private run<T>(operation: Observable<T>, done: (result: T) => void, error: string) {
    if (this.busy()) return;
    this.busy.set(true);
    this.message.set('');
    operation
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: done,
        error: () => this.message.set(error),
      });
  }

  protected loadVersions(after?: string) {
    const space = this.space();
    if (!space) return;
    this.run(
      this.account.versions(space.id, this.sharedOnly(), after),
      (items) => {
        this.library.update((previous) => (after ? [...previous, ...items] : items));
        this.more.set(items.length === 50);
      },
      'Could not load saved versions. Reopen this tab to retry.',
    );
  }

  protected loadMembers() {
    const space = this.space();
    if (space)
      this.run(
        forkJoin({
          members: this.account.members(space.id),
          roles: this.account.permissions(space.id),
        }),
        ({ members, roles }) => {
          this.members.set(members);
          this.roles.set([
            'Viewer',
            'Reviewer',
            'Editor',
            'Admin',
            ...roles.roles.map((r) => r.name),
          ]);
          this.descriptions.set(
            Object.fromEntries(roles.roles.map((r) => [r.name, r.rights.join(', ')])),
          );
        },
        'Could not load members.',
      );
  }

  protected prompt(action: Action) {
    this.message.set('');
    this.roleHint.set('member' in action ? action.member.role : 'Viewer');
    this.action.set(action);
  }

  protected save(action: Action, data: FormData) {
    const value = (key: string) => String(data.get(key) ?? '').trim();
    const name = value('name');
    if (action.kind === 'Create workspace') {
      if (!name) return this.message.set('Enter a workspace name.');
      this.run(
        this.account.createSpace(name),
        (space) => location.assign('/admin/editor?workspace=' + space.id),
        'Could not create the workspace. Check the name and try again.',
      );
    } else if ('space' in action) {
      const deleting = action.kind === 'Delete workspace';
      if (deleting && name !== action.space.name)
        return this.message.set('Enter the exact workspace name to confirm.');
      if (!name) return this.message.set('Enter a workspace name.');
      this.run(
        this.account.updateSpace(action.space, deleting ? null : name),
        () => {
          if (deleting) location.replace('/admin/editor?view=workspaces');
          else {
            this.action.set(null);
            this.message.set('Workspace renamed.');
          }
        },
        deleting
          ? 'Could not delete this workspace. Check that the homepage uses a different workspace and refresh before retrying.'
          : 'Could not rename this workspace. Refresh to check its current name and your access.',
      );
    } else if (action.kind === 'Restore as copy') {
      const space = this.space();
      if (!space || !name) return this.message.set('Enter a title.');
      this.run(
        this.account.restoreVersion(space.id, action.item, name, action.request),
        (id) => this.restored.emit(id),
        'Could not restore this version. Check the source fields and design, then retry.',
      );
    } else {
      const existing = 'member' in action ? action.member : null;
      const email = existing?.email ?? value('email');
      const role = action.kind === 'Remove member' ? null : value('role');
      const space = this.space();
      if (!space || !email) return;
      if (role === existing?.role) return this.action.set(null);
      this.run(
        this.account.changeMember(space.id, email, role, existing?.role ?? null),
        () => {
          this.action.set(null);
          this.members.update((rows) => {
            if (!role) return rows.filter((m) => m.email !== email);
            const updated = { email, role: role as WorkspaceMember['role'], fixed: false };
            return existing
              ? rows.map((m) => (m.email === email ? updated : m))
              : [...rows, updated];
          });
          this.message.set(role ? 'Membership saved.' : 'Member removed.');
        },
        'Check the registered email and current role. Public demo roles are fixed. Refresh members to retry.',
      );
    }
  }

  open(draft: DraftSummary, revision?: Revision, startSharing = false) {
    this.message.set('');
    this.detail.set({ draft, revision, startSharing });
    window.scrollTo(0, 0);
  }

  protected openVersion(item: Revision & { title?: string }, startSharing = false) {
    if (startSharing && !this.account.canShare(item.draft)) return;
    // The saved library and drafts have independent pagination.
    const draft = this.drafts().find((row) => row.id === item.draft) ?? {
      id: item.draft,
      title: item.title || item.name || 'Revision ' + item.number,
      version: item.draftVersion,
      created: item.created,
    };
    this.open(draft, item, startSharing);
  }

  protected beginRestore(item: SavedVersion) {
    this.prompt({ kind: 'Restore as copy', item, request: crypto.randomUUID() });
  }
}
