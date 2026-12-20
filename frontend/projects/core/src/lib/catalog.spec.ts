import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { Catalog } from './catalog';

function load(items: unknown) {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const result = firstValueFrom(TestBed.inject(Catalog).list());
  const http = TestBed.inject(HttpTestingController);
  http.expectOne({ method: 'GET', url: '/v1/designs?kind=component' }).flush({ items });
  http.verify();
  return result;
}

it('projects only public component fields', async () => {
  const component = { id: 'heading', version: 1, origin: 'built-in' };
  await expect(load([{ ...component, owner: 'private' }])).resolves.toEqual([component]);
});

it('rejects unsupported version shapes', async () => {
  await expect(load([{ id: 'heading', version: 0, origin: 'built-in' }])).rejects.toThrow(
    'Invalid component version',
  );
});

it('rejects a missing list', async () => {
  await expect(load(null)).rejects.toThrow('Invalid component list');
});

it('rejects a mixed response instead of displaying a partial catalog', async () => {
  await expect(
    load([
      { id: 'heading', version: 1, origin: 'built-in' },
      { id: 'heading', version: 2, origin: 'private' },
    ]),
  ).rejects.toThrow('Invalid component version');
});
