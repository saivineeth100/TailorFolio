import { inject } from '@angular/core';
import { type CanActivateChildFn, RedirectCommand, Router } from '@angular/router';
import { Account } from 'core';
import { map } from 'rxjs';

export const privateGuard: CanActivateChildFn = (route, state) => {
  const router = inject(Router);
  const path = route.routeConfig?.path;
  if (path !== '' && path !== 'editor' && path !== 'users') return false;
  return inject(Account)
    .check(path === '' ? 'admin' : path)
    .pipe(
      map(
        (ok) =>
          ok ||
          new RedirectCommand(router.parseUrl('/access'), {
            browserUrl: state.url,
            replaceUrl: true,
          }),
      ),
    );
};
