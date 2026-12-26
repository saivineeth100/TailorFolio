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
    sections: [],
    recordSections: [
      {
        heading: 'Summary',
        records: [
          {
            kind: 'About',
            version: 1,
            fields: { summary: 'Platform engineer building tools for deployment teams.' },
          },
        ],
      },
      {
        heading: 'Projects',
        records: [
          {
            kind: 'Project',
            version: 1,
            fields: { overview: 'Built a dashboard to track deployment status.' },
          },
        ],
      },
      {
        heading: 'Achievements',
        records: [
          {
            kind: 'Achievement',
            version: 1,
            fields: { text: 'Reduced checkout API latency by 28%.' },
          },
        ],
      },
      {
        heading: 'Education',
        records: [
          {
            kind: 'Education',
            version: 1,
            variant: 'compact',
            fields: { credential: 'BSc Computer Science' },
          },
        ],
      },
    ],
  };
}
