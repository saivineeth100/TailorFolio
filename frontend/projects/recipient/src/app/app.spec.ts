import { TestBed } from '@angular/core/testing';
import { App } from './app';

it('renders the public career profile and project links without owner controls', () => {
  const view = TestBed.createComponent(App);
  view.detectChanges();
  const page: HTMLElement = view.nativeElement;
  expect(page.querySelector('h1')?.textContent).toBe('Sai Vineeth Tallapudi');
  expect(page.querySelector('tf-heading h2')?.textContent).toBe('Summary');
  expect(page.textContent).toContain('Accounting Companion');
  expect(page.textContent).toContain('CA IPCC');
  expect(
    page.querySelector('a[href="https://github.com/Accounting-Companion/TallyConnector"]'),
  ).toBeTruthy();
  expect(page.textContent).not.toMatch(/Mira Rao|@|Phone:|BSc Computer Science/);
  expect(page.querySelector('input,button,textarea,select')).toBeNull();
});
