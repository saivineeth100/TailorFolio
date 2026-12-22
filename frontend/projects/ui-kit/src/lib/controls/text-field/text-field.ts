import { Component, input } from '@angular/core';

@Component({
  selector: 'tf-text-field',
  styleUrl: './text-field.scss',
  templateUrl: './text-field.html',
})
export class TextField {
  readonly label = input.required<string>();
  readonly name = input.required<string>();
  readonly type = input<'email' | 'password' | 'text'>('text');
  readonly autocomplete = input('off');
  readonly value = input('');
  readonly hint = input('');
}
