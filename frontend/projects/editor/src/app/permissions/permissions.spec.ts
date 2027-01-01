import { TestBed } from '@angular/core/testing';
import { Account } from 'core';
import { of } from 'rxjs';
import { Permissions } from './permissions';

it('shows a workspace permission matrix and keeps member roles separate from draft overrides', () => {
  const permissions = vi.fn(() =>
    of({
      roles: [{ name: 'Writer', rights: ['Edit'], version: 'one' }],
      assignments: [{ email: 'writer@example.test', draft: 'one', role: 'Reviewer' }],
      history: [],
    }),
  );
  TestBed.configureTestingModule({ providers: [{ provide: Account, useValue: { permissions } }] });
  const fixture = TestBed.createComponent(Permissions);
  fixture.componentRef.setInput('workspace', 'studio');
  fixture.componentRef.setInput('drafts', [{ id: 'one', title: 'Design lead' }]);
  fixture.detectChanges();
  expect(permissions).toHaveBeenCalledWith('studio');
  const root: HTMLElement = fixture.nativeElement;
  expect(root.querySelector('tbody tr:last-child')?.textContent).toContain('Writer');
  expect(root.querySelectorAll('tbody tr:last-child td.yes')).toHaveLength(1);
  root.querySelectorAll('nav button')[1].dispatchEvent(new Event('click'));
  fixture.detectChanges();
  expect(root.querySelector('article')?.textContent).toContain('Design lead / Reviewer');
});

it('keeps delegated site history read-only', () => {
  TestBed.configureTestingModule({
    providers: [
      {
        provide: Account,
        useValue: {
          siteAdmin: () => false,
          permissions: () => of({ roles: [], assignments: [], history: [] }),
        },
      },
    ],
  });
  const fixture = TestBed.createComponent(Permissions);
  fixture.detectChanges();
  expect(fixture.nativeElement.textContent).toContain('Permission history');
  expect(fixture.nativeElement.textContent).not.toContain('New role');
});
