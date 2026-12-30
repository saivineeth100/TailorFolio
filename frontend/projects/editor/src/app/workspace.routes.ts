import { inject } from '@angular/core';
import { Account } from 'core';
import type { Routes } from '@angular/router';
import { Access } from './access/access';
import { privateGuard } from './access/private-guard';

export const routes: Routes = [
  // Only a failed guard may show this internal route. Keep the requested URL in the browser.
  {
    path: 'access',
    component: Access,
    canMatch: [
      () => {
        const state = inject(Account).session();
        return state.page === 'login' || state.page === 'forbidden' || state.page === 'denied';
      },
    ],
  },
  {
    path: '',
    canActivateChild: [privateGuard],
    children: [
      { path: 'editor', component: Access },
      { path: 'users', component: Access },
      { path: '', pathMatch: 'full', component: Access },
    ],
  },
  { path: '**', redirectTo: 'editor' },
];
