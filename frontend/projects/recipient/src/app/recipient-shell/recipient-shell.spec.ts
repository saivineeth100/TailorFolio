import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RecipientShell } from './recipient-shell';

it('hosts the public routing outlet', () => {
  TestBed.configureTestingModule({ providers: [provideRouter([])] });
  const fixture = TestBed.createComponent(RecipientShell);
  fixture.detectChanges();
  expect((fixture.nativeElement as HTMLElement).querySelector('router-outlet')).not.toBeNull();
});
