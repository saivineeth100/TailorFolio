import type { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: 'Resume - TailorFolio',
    loadComponent: () => import('./public/homepage').then((m) => m.Homepage),
  },
  {
    path: 'admin',
    title: 'TailorFolio - Workspace',
    loadChildren: () => import('./workspace.routes').then((m) => m.routes),
  },
  {
    path: 'r/:reference',
    title: 'Shared resume - TailorFolio',
    loadComponent: () => import('./public/hosted-share/hosted-share').then((m) => m.HostedShare),
  },
  {
    path: 'viewer/:reference',
    title: 'Shared PDF - TailorFolio',
    loadComponent: () => import('./public/hosted-pdf/hosted-pdf').then((m) => m.HostedPdf),
  },
  { path: '**', redirectTo: '' },
];
