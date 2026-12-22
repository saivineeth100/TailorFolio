import { HttpClient } from '@angular/common/http';
import { Component, DestroyRef, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize, switchMap } from 'rxjs';
import { App } from '../app';

@Component({
  selector: 'app-access',
  imports: [App],
  styleUrl: './access.scss',
  templateUrl: './access.html',
})
export class Access {
  readonly page = input.required<'editor' | 'admin' | 'login' | 'forbidden' | 'denied'>();
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly pending = signal(false);
  protected readonly message = signal('');

  protected login(event: Event, email: string, password: HTMLInputElement) {
    event.preventDefault();
    this.changeSession('login', { email: email.trim(), password: password.value });
    password.value = '';
  }

  protected changeSession(action: 'login' | 'logout', body?: { email: string; password: string }) {
    if (this.pending()) return;
    this.pending.set(true);
    this.message.set('');
    this.http
      .get<{ token: string }>('/v1/auth/csrf')
      .pipe(
        switchMap(({ token }) =>
          this.http.post('/v1/auth/' + action, body ?? {}, {
            headers: { 'X-CSRF-TOKEN': token },
            observe: 'response',
            responseType: 'text',
          }),
        ),
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.pending.set(false)),
      )
      .subscribe({
        next: (response) => {
          // Reload to clear local drafts and recheck this route against the new cookie.
          if (response.status === 204) window.location.reload();
          else this.message.set('Could not confirm the session. Try again.');
        },
        error: (error) => {
          if (action === 'logout' && error.status === 401) window.location.reload();
          else
            this.message.set(
              error.status === 401
                ? 'Check your email and password.'
                : 'Could not reach your account. Try again.',
            );
        },
      });
  }
}
