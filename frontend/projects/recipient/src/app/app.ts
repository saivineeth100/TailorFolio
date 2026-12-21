import { Component } from '@angular/core';
import { ResumePage, type ResumeContent } from 'resume-components';
@Component({
  selector: 'app-root',
  imports: [ResumePage],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly sample: ResumeContent = {
    name: 'Mira Rao',
    email: 'mira@example.org',
    sections: [
      { heading: 'Summary', text: 'Platform engineer building tools for deployment teams.' },
      { heading: 'Projects', text: 'Built a dashboard to track deployment status.' },
      { heading: 'Achievements', text: 'Reduced checkout API latency by 28%.' },
      { heading: 'Education', text: 'BSc Computer Science' },
    ],
  };
}
