import { HttpClient } from '@angular/common/http';
import { inject } from '@angular/core';
import { Route, Routes } from '@angular/router';
import { catchError, map, of } from 'rxjs';
import { Access } from './access/access';

function privatePage(page: 'editor' | 'admin'): Route {
  return {
    path: page === 'admin' ? '' : page,
    pathMatch: 'full',
    component: Access,
    resolve: {
      page: () =>
        inject(HttpClient)
          .get('/v1/access/' + page, { observe: 'response', responseType: 'text' })
          .pipe(
            map((response) => (response.status === 204 ? page : 'denied')),
            catchError((error) =>
              of(error.status === 401 ? 'login' : error.status === 403 ? 'forbidden' : 'denied'),
            ),
          ),
    },
  };
}

export const routes: Routes = [privatePage('editor'), privatePage('admin')];
