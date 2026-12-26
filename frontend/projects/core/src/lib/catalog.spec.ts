import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { Catalog } from './catalog';

function load(body: Record<string, unknown> | null) {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const result = firstValueFrom(TestBed.inject(Catalog).list());
  const http = TestBed.inject(HttpTestingController);
  http.expectOne({ method: 'GET', url: '/v1/designs?kind=component' }).flush(body);
  http.verify();
  return result;
}

it('projects only public component fields', async () => {
  const component = { id: 'heading', version: 1, origin: 'built-in' };
  await expect(load({ items: [{ ...component, owner: 'private' }] })).resolves.toEqual([component]);
});

it('accepts an authorized custom component version', async () => {
  const component = { id: 'custom-project', version: 2, origin: 'custom' };
  await expect(
    load({ items: [{ ...component, definition: { name: 'Project' } }] }),
  ).resolves.toEqual([component]);
});

it.each([0, -1, 1.5, '1', Number.MAX_SAFE_INTEGER + 1])(
  'rejects invalid version %s',
  async (version) => {
    await expect(load({ items: [{ id: 'heading', version, origin: 'built-in' }] })).rejects.toThrow(
      'Invalid component version',
    );
  },
);

it.each([null, {}, { items: null }, { items: {} }])(
  'rejects malformed catalog %j',
  async (body) => {
    await expect(load(body)).rejects.toThrow('Invalid component list');
  },
);

it('accepts an empty catalog', async () => {
  await expect(load({ items: [] })).resolves.toEqual([]);
});

it('rejects a mixed response instead of displaying a partial catalog', async () => {
  await expect(
    load({
      items: [
        { id: 'heading', version: 1, origin: 'built-in' },
        { id: 'heading', version: 2, origin: 'private' },
      ],
    }),
  ).rejects.toThrow('Invalid component version');
});
