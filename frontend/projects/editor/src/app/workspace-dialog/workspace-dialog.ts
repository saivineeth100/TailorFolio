import { NgTemplateOutlet } from '@angular/common';
import {
  type AfterViewInit,
  Component,
  DestroyRef,
  type ElementRef,
  inject,
  input,
  output,
  viewChild,
} from '@angular/core';

@Component({
  imports: [NgTemplateOutlet],
  selector: 'app-workspace-dialog',
  styleUrl: './workspace-dialog.scss',
  templateUrl: './workspace-dialog.html',
})
export class WorkspaceDialog implements AfterViewInit {
  readonly heading = input.required<string>();
  readonly action = input('');
  readonly destructive = input(false);
  readonly busy = input(false);
  readonly error = input('');
  readonly cancelled = output<void>();
  readonly submitted = output<FormData>();
  private readonly modal = viewChild.required<ElementRef<HTMLDialogElement>>('modal');

  private readonly destroy = inject(DestroyRef);
  ngAfterViewInit() {
    const dialog = this.modal().nativeElement;
    dialog.showModal();
    const target = !this.action()
      ? '[data-dialog-focus]'
      : this.destructive()
        ? 'input, .cancel'
        : 'input, select';
    dialog.querySelector<HTMLElement>(target)?.focus();
    this.destroy.onDestroy(() => dialog.close());
  }

  protected cancel(event: Event) {
    event.preventDefault();
    if (!this.busy()) this.cancelled.emit();
  }

  protected submit(event: Event, form: HTMLFormElement) {
    event.preventDefault();
    if (!this.busy()) this.submitted.emit(new FormData(form));
  }
}
