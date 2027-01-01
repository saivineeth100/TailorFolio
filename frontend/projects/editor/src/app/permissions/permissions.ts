import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, input, signal, computed, type OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  Account,
  type Assignment,
  type CustomRole,
  type PermissionPanel,
  type WorkspaceMember,
} from 'core';
import { finalize } from 'rxjs';
import type { DraftSummary } from '../fork-editor/draft-api';
import { WorkspaceDialog } from '../workspace-dialog/workspace-dialog';

const workspaceRights = [
  [
    'Edit',
    'Edit',
    'Change content and design. At workspace level, also create drafts and edit the profile and library.',
  ],
  ['Approve', 'Approve', 'Approve saved layouts and name or rename revisions.'],
  ['Share', 'Share', 'Create and withdraw links, export PDFs and read engagement reports.'],
];
const siteRights = [
  ['Directory', 'View users', 'See registered accounts, status and site roles.'],
  [
    'ManageUsers',
    'Manage users',
    'Grant or remove User access for ordinary accounts. Requires View users.',
  ],
  ['Audit', 'View history', 'Review site role assignments and permission changes.'],
];
const siteDraft = '00000000-0000-0000-0000-000000000000';
type Action =
  | { kind: 'New role' | 'Edit permissions' | 'Delete role'; role?: CustomRole }
  | { kind: 'Assign role' | 'Change role' | 'Remove assignment'; assignment?: Assignment };

@Component({
  imports: [DatePipe, WorkspaceDialog],
  selector: 'app-permissions',
  styleUrl: './permissions.scss',
  templateUrl: './permissions.html',
})
export class Permissions implements OnInit {
  readonly workspace = input<string>();
  readonly drafts = input<readonly DraftSummary[]>([]);
  readonly members = input<readonly WorkspaceMember[]>([]);
  private readonly account = inject(Account);
  private readonly destroy = inject(DestroyRef);
  protected readonly canManage = computed(() => !!this.workspace() || this.account.siteAdmin());
  protected readonly rights = computed(() => (this.workspace() ? workspaceRights : siteRights));
  protected readonly builtins = computed(() =>
    this.workspace()
      ? [
          { name: 'Admin', rights: ['Edit', 'Approve', 'Share'] },
          { name: 'Editor', rights: ['Edit', 'Share'] },
          { name: 'Reviewer', rights: ['Approve'] },
          { name: 'Viewer', rights: [] },
        ]
      : [
          { name: 'Admin', rights: ['Directory', 'ManageUsers', 'Audit'] },
          { name: 'User', rights: [] },
        ],
  );
  protected readonly eligible = computed(() =>
    this.members().filter((m) => !m.fixed && m.role !== 'Admin'),
  );
  protected readonly data = signal<PermissionPanel | null>(null);
  protected readonly action = signal<Action | null>(null);
  protected readonly options = computed(() => [
    ...(this.workspace() ? ['Editor', 'Reviewer', 'Viewer'] : []),
    ...(this.data()?.roles.map((r) => r.name) ?? []),
  ]);
  protected readonly tab = signal('Roles');
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly error = signal('');
  protected readonly selected = signal<string[]>([]);

  ngOnInit() {
    if (!this.canManage()) this.tab.set('History');
    this.load();
  }

  protected title(id: string) {
    return this.drafts().find((d) => d.id === id)?.title ?? id;
  }
  protected load() {
    this.busy.set(true);
    this.error.set('');
    this.account
      .permissions(this.workspace())
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (data) => this.data.set(data),
        error: () => {
          this.data.set(null);
          this.error.set('Could not load permissions. Check your access and retry.');
        },
      });
  }
  protected open(action: Action) {
    this.message.set('');
    this.error.set('');
    this.selected.set('role' in action && action.role ? action.role.rights : []);
    this.action.set(action);
  }
  protected toggle(key: string, checked: boolean) {
    const rights = new Set(this.selected());
    if (checked) rights.add(key);
    else rights.delete(key);
    if (key === 'ManageUsers' && checked) rights.add('Directory');
    if (key === 'Directory' && !checked) rights.delete('ManageUsers');
    this.selected.set([...rights]);
  }
  protected save(action: Action, form: FormData) {
    const value = (key: string) => String(form.get(key) ?? '').trim();
    let section: 'roles' | 'assignments';
    let body: object;
    if (
      action.kind === 'New role' ||
      action.kind === 'Edit permissions' ||
      action.kind === 'Delete role'
    ) {
      const rights = action.kind === 'Delete role' ? null : this.selected();
      if (rights && !rights.length) return this.error.set('Choose at least one permission.');
      section = 'roles';
      body = {
        name: action.role?.name ?? value('name'),
        version: action.role?.version ?? null,
        rights,
      };
    } else {
      const existing = 'assignment' in action ? action.assignment : undefined;
      section = 'assignments';
      body = {
        email: existing?.email ?? value('email'),
        draft: existing?.draft ?? (this.workspace() ? value('draft') : siteDraft),
        role: action.kind === 'Remove assignment' ? null : value('role'),
        expectedRole: existing?.role ?? null,
      };
    }
    this.busy.set(true);
    this.account
      .savePermissions(this.workspace(), section, body)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: () => {
          this.action.set(null);
          this.message.set('Permissions updated.');
          this.load();
        },
        error: () => {
          this.busy.set(false);
          this.error.set(
            action.kind === 'Delete role'
              ? 'Reassign everyone using this role before deleting it. Refresh if the role changed.'
              : section === 'roles'
                ? 'Check the role name and permissions. Use a unique name or refresh if the role changed.'
                : 'Choose an eligible account and a different role. To update an existing assignment, use Change role.',
          );
        },
      });
  }
}
