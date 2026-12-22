import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { Account, type Defaults, type SaveDefaults } from 'core';
import { finalize } from 'rxjs';

@Component({
  imports: [ReactiveFormsModule],
  selector: 'app-print-settings',
  host: { '(window:beforeunload)': 'warn($event)' },
  styleUrl: './print-settings.scss',
  templateUrl: './print-settings.html',
})
export class PrintSettings {
  private readonly account = inject(Account);
  private readonly destroyRef = inject(DestroyRef);
  private workspace = '';
  private version = 0;
  private attempt?: SaveDefaults;
  protected readonly ready = signal(false);
  protected readonly pending = signal(false);
  protected readonly retry = signal(false);
  protected readonly conflict = signal(false);
  protected readonly status = signal('');
  protected readonly form = new FormGroup({
    paper: new FormControl<Defaults['paper']>('a4', { nonNullable: true }),
    orientation: new FormControl<Defaults['orientation']>('portrait', { nonNullable: true }),
  });
  constructor() {
    this.form.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => {
      this.attempt = undefined;
      this.retry.set(false);
      if (!this.conflict()) this.status.set('Unsaved changes');
    });
    this.load();
  }
  protected warn(event: BeforeUnloadEvent) {
    if (this.form.dirty) event.preventDefault();
  }
  protected load() {
    if (this.pending()) return;
    this.pending.set(true);
    this.status.set('Loading settings...');
    this.account
      .settings()
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => {
          this.pending.set(false);
          if (!this.ready() || this.conflict()) this.status.set('Settings unavailable. Try again.');
        }),
      )
      .subscribe({
        next: (settings) => {
          this.workspace = settings.workspace;
          this.version = settings.version;
          this.form.reset(
            { paper: settings.paper, orientation: settings.orientation },
            { emitEvent: false },
          );
          this.attempt = undefined;
          this.ready.set(true);
          this.conflict.set(false);
          this.retry.set(false);
          this.status.set('Up to date');
        },
        error: () => this.status.set('Settings unavailable. Try again.'),
      });
  }
  protected save() {
    if (this.pending() || !this.ready() || this.conflict()) return;
    this.attempt ??= {
      key: crypto.randomUUID(),
      workspace: this.workspace,
      version: this.version,
      ...this.form.getRawValue(),
    };
    this.pending.set(true);
    this.retry.set(false);
    this.status.set('Saving...');
    this.account
      .save(this.attempt)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => {
          this.pending.set(false);
          if (this.attempt && !this.conflict()) {
            this.retry.set(true);
            this.status.set("Couldn't save. Your choices are still here.");
          }
        }),
      )
      .subscribe({
        next: (version) => {
          this.version = version;
          this.attempt = undefined;
          this.form.markAsPristine();
          this.status.set('Saved');
        },
        error: (error) => {
          if (error.status === 412 || error.status === 409) {
            this.conflict.set(true);
            this.status.set('Settings changed elsewhere. Your choices are still shown.');
          }
        },
      });
  }
}
