import { Permissions } from '../permissions/permissions';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Account, type Member, type Role } from 'core';
import { finalize, switchMap } from 'rxjs';

@Component({
  imports: [RouterLink, Permissions],
  selector: 'app-users',
  styleUrl: './users.scss',
  templateUrl: './users.html',
})
export class Users {
  protected readonly account = inject(Account);
  protected readonly showPermissions = signal(!this.account.hasSite('Directory'));
  private readonly destroyRef = inject(DestroyRef);
  protected readonly members = signal<Member[]>([]);
  protected readonly pending = signal(false);
  protected readonly status = signal('');
  protected readonly failed = signal(false);
  protected readonly roles = ['User', 'Admin'] as const;
  protected readonly confirm = signal<{ user: Member; role: Role } | null>(null);
  constructor() {
    if (this.account.hasSite('Directory')) this.load();
  }
  protected self(user: Member) {
    const session = this.account.session();
    return 'id' in session && session.id === user.id;
  }
  protected load() {
    if (this.pending()) return;
    const change = this.confirm();
    this.confirm.set(null);
    this.pending.set(true);
    this.failed.set(false);
    this.status.set(change ? 'Updating access...' : 'Loading accounts...');
    const request = change
      ? this.account
          .changeRole(change.user, change.role)
          .pipe(switchMap(() => this.account.users()))
      : this.account.users();
    request
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.pending.set(false)),
      )
      .subscribe({
        next: (users) => {
          this.members.set(users);
          this.status.set(change ? 'Access updated.' : users.length + ' accounts');
        },
        error: (error) => {
          this.failed.set(true);
          this.status.set(
            error.status === 409
              ? 'Role unchanged. Keep at least one active administrator.'
              : 'Could not confirm access. Refresh the account list.',
          );
        },
      });
  }
}
