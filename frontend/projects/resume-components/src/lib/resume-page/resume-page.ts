import { Component, input } from '@angular/core';
import { Heading } from '../primitives/heading/heading';

export interface ResumeContent {
  readonly name: string;
  readonly email: string;
  readonly sections: readonly { readonly heading: string; readonly text: string }[];
}

@Component({
  selector: 'tf-resume-page',
  imports: [Heading],
  styleUrl: './resume-page.scss',
  templateUrl: './resume-page.html',
})
export class ResumePage {
  readonly page = input.required<ResumeContent>();
}
