import { Component, input } from '@angular/core';

@Component({
  selector: 'tf-heading',
  styleUrl: './heading.scss',
  templateUrl: './heading.html',
})
export class Heading {
  readonly text = input.required<string>();
}
