import { Component } from '@angular/core';
import { ResumePage, sampleResume } from 'resume-components';
@Component({
  selector: 'app-root',
  imports: [ResumePage],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly sample = sampleResume();
}
