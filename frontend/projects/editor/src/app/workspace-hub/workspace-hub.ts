import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, input, output, signal, type OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Account, type SavedVersion, type WorkspaceMember } from 'core';
import { finalize, type Observable } from 'rxjs';
import { ReviewSharing } from '../review-sharing/review-sharing';
import type { DraftSummary } from '../fork-editor/draft-api';

type Page = 'Workspaces' | 'Drafts' | 'Saved resumes' | 'Sharing' | 'Members';

@Component({
  imports: [DatePipe, ReviewSharing],
  selector: 'app-workspace-hub',
  styleUrl: './workspace-hub.scss',
  templateUrl: './workspace-hub.html',
})
export class WorkspaceHub implements OnInit {
  readonly drafts = input.required<readonly DraftSummary[]>();
  readonly restored = output<string>();
  protected readonly account = inject(Account);
  protected readonly space = this.account.activeSpace;
  protected readonly tabs: Page[] = ['Drafts', 'Saved resumes', 'Sharing', 'Members'];
  protected readonly roles = ['Viewer', 'Reviewer', 'Editor', 'Admin'];
  protected readonly page = signal<Page>('Drafts');
  protected readonly library = signal<readonly SavedVersion[]>([]);
  protected readonly members = signal<readonly WorkspaceMember[]>([]);
  protected readonly more = signal(false);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly detail = signal<{ draft: DraftSummary; revision?: SavedVersion } | null>(null);
  protected readonly restore = signal<SavedVersion | null>(null);
  private readonly destroy = inject(DestroyRef);
  private restoreKey = '';

  ngOnInit() {
    if (this.account.directoryOpen()) this.show('Workspaces');
  }

  show(page: Page) {
    if (this.busy()) return;
    this.detail.set(null);
    this.restore.set(null);
    this.message.set('');
    this.page.set(page);
    if (page === 'Members') this.loadMembers();
    if (page === 'Sharing' || page === 'Saved resumes') {
      this.library.set([]);
      this.more.set(false);
      this.loadVersions();
    }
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
      this.account.versions(space.id, this.page() === 'Sharing', after),
      (items) => {
        this.library.update((previous) => (after ? [...previous, ...items] : items));
        this.more.set(items.length === 50);
      },
      'Could not load saved versions. Reopen this tab to retry.',
    );
  }

  protected create(name: string) {
    if (!name.trim()) return;
    this.run(
      this.account.createSpace(name.trim()),
      (space) => location.assign('/admin/editor?workspace=' + space.id),
      'Could not create the workspace. Refresh the list before retrying.',
    );
  }

  protected loadMembers() {
    const space = this.space();
    if (space)
      this.run(
        this.account.members(space.id),
        (rows) => this.members.set(rows),
        'Could not load members.',
      );
  }

  protected change(
    email: string,
    role: string | null,
    previous: string | null,
    form?: HTMLFormElement,
  ) {
    const space = this.space();
    if (!space || role === previous || !email.trim()) return;
    if (role === null && !confirm('Remove ' + email + ' from this workspace?')) return;
    this.run(
      this.account.changeMember(space.id, email.trim(), role, previous),
      () => {
        form?.reset();
        this.members.update((rows) =>
          role
            ? [
                ...rows.filter((m) => m.email !== email),
                { email: email.trim(), role: role as WorkspaceMember['role'], fixed: false },
              ]
            : rows.filter((m) => m.email !== email),
        );
        this.message.set(role ? 'Membership saved.' : 'Member removed.');
      },
      'Check the registered email and current role. Public demo roles are fixed. Refresh members to retry.',
    );
  }

  open(draft: DraftSummary, revision?: SavedVersion) {
    this.message.set('');
    this.detail.set({ draft, revision });
    window.scrollTo(0, 0);
  }

  protected openVersion(item: SavedVersion) {
    const draft = this.drafts().find((row) => row.id === item.draft);
    if (draft) this.open(draft, item);
    else this.message.set('Refresh the workspace to load this draft.');
  }

  protected beginRestore(item: SavedVersion) {
    this.restore.set(item);
    this.restoreKey = crypto.randomUUID();
  }

  protected copy(item: SavedVersion, title: string) {
    const space = this.space();
    if (!space || !title.trim()) return;
    this.run(
      this.account.restoreVersion(space.id, item, title.trim(), this.restoreKey),
      (id) => this.restored.emit(id),
      'Could not restore this version. Check the source fields and design, then retry.',
    );
  }
}
