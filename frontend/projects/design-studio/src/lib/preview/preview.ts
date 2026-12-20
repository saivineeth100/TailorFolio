import { Component, input, output } from '@angular/core';
import { Heading } from 'resume-components';

@Component({
  selector: 'tf-preview',
  imports: [Heading],
  styleUrl: './preview.scss',
  templateUrl: './preview.html',
})
export class Preview {
  readonly title = input.required<string>();
  readonly titleChange = output<string>();
}
