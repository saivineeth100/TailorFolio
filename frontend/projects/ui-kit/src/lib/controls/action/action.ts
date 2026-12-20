import { Component, input, output } from '@angular/core';

@Component({
  selector: 'tf-action',
  styleUrl: './action.scss',
  templateUrl: './action.html',
})
export class Action {
  readonly disabled = input(false);
  readonly activated = output<void>();
}
