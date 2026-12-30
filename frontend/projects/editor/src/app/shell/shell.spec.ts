import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Shell } from './shell';

it('hosts the shared routing outlet', () => {
  TestBed.configureTestingModule({ providers: [provideRouter([])] });
  const fixture = TestBed.createComponent(Shell);
  fixture.detectChanges();
  expect((fixture.nativeElement as HTMLElement).querySelector('router-outlet')).not.toBeNull();
});
