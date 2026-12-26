import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { map } from 'rxjs';

export interface ComponentVersion {
  readonly id: string;
  readonly version: number;
  readonly origin: 'built-in' | 'custom';
}

function readVersion(value: unknown): ComponentVersion {
  if (
    value &&
    typeof value === 'object' &&
    'id' in value &&
    typeof value.id === 'string' &&
    value.id.trim() &&
    'version' in value &&
    typeof value.version === 'number' &&
    Number.isSafeInteger(value.version) &&
    value.version > 0 &&
    'origin' in value &&
    (value.origin === 'built-in' || value.origin === 'custom')
  ) {
    return { id: value.id, version: value.version, origin: value.origin };
  }
  throw new Error('Invalid component version');
}

@Service()
export class Catalog {
  private readonly http = inject(HttpClient);

  list() {
    return this.http.get<unknown>('/v1/designs', { params: { kind: 'component' } }).pipe(
      map((response) => {
        if (
          !response ||
          typeof response !== 'object' ||
          !('items' in response) ||
          !Array.isArray(response.items)
        ) {
          throw new Error('Invalid component list');
        }
        return response.items.map(readVersion);
      }),
    );
  }
}
