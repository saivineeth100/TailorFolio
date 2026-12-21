import { Component, input } from '@angular/core';
import { App } from '../app';

@Component({
  selector: 'app-access',
  imports: [App],
  styleUrl: './access.scss',
  templateUrl: './access.html',
})
export class Access {
  readonly page = input.required<'editor' | 'admin' | 'denied'>();
}
