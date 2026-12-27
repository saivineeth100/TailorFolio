import type { Routes } from '@angular/router';
import { App } from './app';

export const routes: Routes = [
  { path: '', pathMatch: 'full', component: App },
  {
    path: 'r/:reference',
    loadComponent: () => import('./hosted-share/hosted-share').then((m) => m.HostedShare),
  },
  {
    path: 'viewer/:reference',
    loadComponent: () => import('./hosted-pdf/hosted-pdf').then((m) => m.HostedPdf),
  },
];
