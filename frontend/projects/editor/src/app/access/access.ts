import {
  Component,
  DestroyRef,
  ElementRef,
  type ViewRef,
  TemplateRef,
  ViewContainerRef,
  afterNextRender,
  effect,
  inject,
  Injector,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgTemplateOutlet } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { exhaustMap, filter, finalize, interval, Subject, switchMap, EMPTY } from 'rxjs';
import { Account, type AuthAction } from 'core';
import { TextField } from 'ui-kit';
import { App } from '../app';
import { Users } from '../users/users';
import { PrintSettings } from '../print-settings/print-settings';

const titles = {
  login: 'Sign in',
  register: 'Create account',
  'verify-email': 'Verify email',
  'forgot-password': 'Recover account',
  'reset-password': 'Reset password',
};
type Mode = keyof typeof titles;

@Component({
  selector: 'app-access',
  imports: [App, Users, RouterLink, TextField, PrintSettings, NgTemplateOutlet],
  templateUrl: './access.html',
  styleUrl: './access.scss',
  host: {
    '(window:pagehide)': 'suspend()',
    '(window:pageshow)': 'restore($event)',
    '(document:visibilitychange)': 'visibility()',
  },
})
export class Access {
  protected readonly account = inject(Account);
  private readonly router = inject(Router);
  protected readonly session = this.account.session;
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly slot = viewChild.required('slot', { read: ViewContainerRef });
  private readonly editor = viewChild.required<TemplateRef<unknown>>('editor');
  private parked: ViewRef | null = null;
  private owner = '';
  private focusTarget?: HTMLElement;
  protected readonly mode = signal<Mode>('login');
  protected readonly titles = titles;
  protected readonly email = signal('');
  protected readonly pending = signal(false);
  protected readonly message = signal('');
  protected readonly unsaved = signal(false);
  protected readonly settingsOpen = signal(false);
  protected readonly settingsVisited = signal(false);

  private readonly visibilityChecks = new Subject<boolean>();
  protected readonly returning = signal(false);

  constructor() {
    this.visibilityChecks
      .pipe(
        switchMap((visible) => {
          if (!visible) return EMPTY;
          this.returning.set(true);
          return this.account.heartbeat(true).pipe(finalize(() => this.returning.set(false)));
        }),
        takeUntilDestroyed(),
      )
      .subscribe();
    // Remove editor nodes on expiry, retaining only this tab's view for the original account.
    effect(() => {
      const session = this.session();
      const container = this.slot();
      if (session.page === 'editor') {
        if (this.owner !== session.id) this.discard();
        this.owner = session.id;
        if (this.parked) {
          container.insert(this.parked);
          this.parked = null;
        } else if (!container.length) container.createEmbeddedView(this.editor());
      } else if (session.page === 'forbidden' || 'id' in session) {
        this.discard();
      } else if (container.length) {
        const active = document.activeElement;
        if (active instanceof HTMLElement) this.focusTarget = active;
        this.element.nativeElement.querySelector<HTMLDialogElement>('dialog[open]')?.close();
        this.parked = container.detach();
      }
      if (session.page !== 'checking' && session.page !== 'login') this.focus();
    });
    this.destroyRef.onDestroy(() => this.parked?.destroy());
    interval(60_000)
      .pipe(
        filter(
          () => 'id' in this.session() && !document.hidden && !this.pending() && !this.returning(),
        ),
        exhaustMap(() => this.account.heartbeat()),
        takeUntilDestroyed(),
      )
      .subscribe();
  }

  private discard() {
    this.parked?.destroy();
    this.parked = null;
    this.slot().clear();
    this.owner = '';
    this.focusTarget = undefined;
    this.unsaved.set(false);
    this.settingsOpen.set(false);
    this.settingsVisited.set(false);
  }
  protected openAdministration() {
    if (!this.unsaved() || window.confirm('Leave the workspace and discard unsaved changes?'))
      void this.router.navigateByUrl('/admin');
  }

  protected suspend() {
    this.account.suspend();
  }
  protected restore(event: PageTransitionEvent) {
    if (event.persisted) this.recheck();
  }
  protected visibility() {
    if (this.pending()) return;
    if ('id' in this.session()) {
      this.visibilityChecks.next(!document.hidden);
    } else if (!document.hidden && this.session().page === 'checking') this.recheck();
  }
  protected recheck() {
    this.account.check().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
  }

  private focus() {
    afterNextRender(
      () => {
        const target = this.focusTarget;
        if (this.session().page === 'editor' && target?.isConnected) {
          target.focus();
          this.focusTarget = undefined;
        } else
          (
            this.element.nativeElement.querySelector<HTMLElement>('[role=alert]:not(:empty)') ??
            this.element.nativeElement.querySelector<HTMLElement>('h1')
          )?.focus();
      },
      { injector: this.injector },
    );
  }

  protected show(mode: Mode, message = '') {
    this.mode.set(mode);
    this.message.set(message);
    this.focus();
  }
  protected submit(event: Event, form: HTMLFormElement) {
    event.preventDefault();
    if (this.pending()) return;
    const data = new FormData(form);
    const email = String(data.get('email') ?? '').trim();
    this.email.set(email);
    const body: Record<string, string> = { email };
    for (const key of ['password', 'code']) {
      const input = form.elements.namedItem(key);
      if (input instanceof HTMLInputElement) {
        body[key] = key === 'code' ? input.value.trim() : input.value;
        if (key === 'password') input.value = '';
      }
    }
    this.send(this.mode(), body);
  }

  protected send(action: AuthAction, body: Record<string, string> = {}) {
    if (this.pending()) return;
    if (
      action === 'logout' &&
      this.unsaved() &&
      !window.confirm('Signing out will discard unsaved profile changes. Sign out anyway?')
    )
      return;
    this.pending.set(true);
    this.message.set('');
    if (action === 'logout') {
      this.suspend();
      this.discard();
      this.email.set('');
      this.mode.set('login');
    }
    this.account
      .authenticate(action, body)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.pending.set(false)),
      )
      .subscribe({
        next: () => {
          switch (action) {
            case 'login':
            case 'logout':
              this.show('login');
              this.email.set('');
              this.recheck();
              break;
            case 'register':
              this.show(
                'verify-email',
                'If registration succeeded, check your email for a verification code.',
              );
              break;
            case 'forgot-password':
              this.show(
                'reset-password',
                'If the account is eligible, a reset code is on its way.',
              );
              break;
            case 'verify-email':
              this.show('login', 'Email verified. Sign in to continue.');
              break;
            case 'reset-password':
              this.show('login', 'Password updated. Sign in again.');
              break;
          }
        },
        error: (error) => {
          if (action === 'logout') {
            this.recheck();
            this.message.set('Sign-out could not be confirmed.');
            return;
          }
          this.message.set(
            error.status === 401
              ? 'Check your email and password.'
              : error.status === 400
                ? 'Check your details, password requirements and any email code.'
                : 'Could not reach your account. Try again.',
          );
          this.focus();
        },
      });
  }
}
