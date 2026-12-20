import { Component, signal } from '@angular/core';
import { Preview } from 'design-studio';
import { Action } from 'ui-kit';

@Component({
  selector: 'app-root',
  imports: [Preview, Action],
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  protected readonly initialTitle = 'Experience';
  protected readonly title = signal(this.initialTitle);
}
