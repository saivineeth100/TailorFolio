import { DOCUMENT } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  input,
  output,
  type OnInit,
  signal,
} from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import {
  catchError,
  combineLatest,
  concat,
  distinctUntilChanged,
  EMPTY,
  filter,
  fromEvent,
  ignoreElements,
  map,
  merge,
  of,
  startWith,
  switchMap,
  take,
  takeUntil,
  timer,
} from 'rxjs';
import { hostedBundlePath } from '../hosted-reference';

export type MeasurementConsent = { proof: string; expiresAt: number };

type Notice = { text: string; challenge: string; expiresAt: string; sessionScope?: string };
type Choice =
  | { kind: 'hidden' }
  | { kind: 'available'; notice: Notice }
  | { kind: 'sending' }
  | { kind: 'finished'; message: string };

export const measurementRequestOptions = {
  credentials: 'omit',
  referrerPolicy: 'no-referrer',
  timeout: 5_000,
} as const;
const unavailable = 'Activity measurement is unavailable.';
const maxTokenLength = 4096;
const sessionStorageKey = 'tailorfolio.web-measurement-session';
const minForegroundMs = 1_000;
const maxNavigationMs = 30 * 60 * 1_000;

function hasCurrentExpiry(value: unknown): value is { expiresAt: string } {
  return (
    typeof value === 'object' &&
    value !== null &&
    'expiresAt' in value &&
    typeof value.expiresAt === 'string' &&
    Date.parse(value.expiresAt) > Date.now()
  );
}

function isToken(value: unknown): value is string {
  return typeof value === 'string' && value.length > 0 && value.length <= maxTokenLength;
}

@Component({
  selector: 'app-measurement-choice',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './measurement-choice.html',
  styleUrl: './measurement-choice.scss',
})
export class MeasurementChoice implements OnInit {
  readonly reference = input.required<string>();
  readonly resumeAvailable = input(false);
  readonly surface = input<'web' | 'viewer'>('web');
  readonly viewerConsent = output<MeasurementConsent>();
  readonly downloadConsent = output<MeasurementConsent>();
  readonly linkConsent = output<MeasurementConsent>();
  private readonly available = toObservable(this.resumeAvailable);
  private readonly document = inject(DOCUMENT);
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  protected readonly choice = signal<Choice>({ kind: 'hidden' });

  ngOnInit() {
    this.loadNotice();
  }

  protected decline() {
    const current = this.choice();
    if (current.kind === 'available') {
      this.storeSession(current.notice.sessionScope, null, null);
      this.choice.set({ kind: 'finished', message: 'Activity measurement is off for this visit.' });
    }
  }

  protected accept() {
    const current = this.choice();
    if (current.kind !== 'available') return;
    if (Date.parse(current.notice.expiresAt) <= Date.now()) {
      this.loadNotice();
      return;
    }

    this.choice.set({ kind: 'sending' });
    const url = this.measurementPath();
    const viewer = this.surface() === 'viewer';
    const { challenge, sessionScope } = current.notice;
    const session = viewer ? null : this.readSession(sessionScope);
    this.http
      .post<unknown>(
        url,
        { challenge, accepted: true, ...(session ? { session } : {}) },
        measurementRequestOptions,
      )
      .pipe(
        switchMap((response) => {
          if (!hasCurrentExpiry(response) || !('proof' in response) || !isToken(response.proof)) {
            return of(unavailable);
          }
          const signal = { proof: response.proof };
          const downloadAllowed =
            viewer && 'downloadAllowed' in response && response.downloadAllowed === true;
          const downloadMessage = 'Download measurement allowed for this visit.';
          if (downloadAllowed) {
            this.downloadConsent.emit({ ...signal, expiresAt: Date.parse(response.expiresAt) });
          }
          if (
            viewer &&
            'viewerActivityAllowed' in response &&
            response.viewerActivityAllowed === false
          ) {
            return of(downloadAllowed ? downloadMessage : unavailable);
          }
          const linkAllowed = !viewer && 'linkAllowed' in response && response.linkAllowed === true;
          const linkMessage = 'Link measurement allowed for this visit.';
          if (linkAllowed) {
            this.linkConsent.emit({ ...signal, expiresAt: Date.parse(response.expiresAt) });
          }
          if (
            !viewer &&
            'webActivityAllowed' in response &&
            response.webActivityAllowed === false
          ) {
            return of(linkAllowed ? linkMessage : unavailable);
          }
          return this.http
            .post<void>(url + (viewer ? '/viewer-request' : '/page-request'), signal, {
              ...measurementRequestOptions,
              observe: 'response',
            })
            .pipe(
              switchMap(({ headers }) => {
                if (viewer) {
                  if (
                    'pageVisibilityAllowed' in response &&
                    response.pageVisibilityAllowed === true
                  ) {
                    this.viewerConsent.emit({
                      ...signal,
                      expiresAt: Date.parse(response.expiresAt),
                    });
                  }
                  return of(
                    downloadAllowed
                      ? 'Viewer and download measurement allowed for this visit.'
                      : 'Viewer measurement allowed for this visit.',
                  );
                }

                this.storeSession(
                  sessionScope,
                  headers.get('X-TailorFolio-Session'),
                  headers.get('X-TailorFolio-Session-Expires'),
                );
                const pixel = headers.get('X-TailorFolio-Pixel');
                return concat(
                  of(
                    linkAllowed
                      ? 'Visit and link measurement allowed.'
                      : 'Activity measurement allowed for this visit.',
                  ),
                  merge(
                    isToken(pixel)
                      ? this.http
                          .get(url + '/pixel', {
                            ...measurementRequestOptions,
                            headers: { 'X-TailorFolio-Pixel': pixel },
                            responseType: 'blob',
                          })
                          .pipe(catchError(() => EMPTY))
                      : EMPTY,
                    this.waitForForeground(Date.parse(response.expiresAt)).pipe(
                      switchMap(() =>
                        this.http.post<void>(
                          url + '/page-visible',
                          signal,
                          measurementRequestOptions,
                        ),
                      ),
                      catchError(() => EMPTY),
                    ),
                  ).pipe(ignoreElements()),
                );
              }),
              catchError(() =>
                of(linkAllowed ? linkMessage : downloadAllowed ? downloadMessage : unavailable),
              ),
            );
        }),
        catchError(() => of(unavailable)),
        takeUntilDestroyed(this.destroy),
      )
      .subscribe((message) => this.choice.set({ kind: 'finished', message }));
  }

  private waitForForeground(expiresAt: number) {
    const visible = fromEvent(this.document, 'visibilitychange').pipe(
      startWith(null),
      map(() => this.document.visibilityState === 'visible'),
      distinctUntilChanged(),
    );
    return combineLatest([this.available, visible]).pipe(
      // A hidden tab or an access recheck interrupts the continuous interval.
      switchMap(([available, foreground]) =>
        available && foreground ? timer(minForegroundMs) : EMPTY,
      ),
      filter(
        () =>
          this.resumeAvailable() &&
          this.document.visibilityState === 'visible' &&
          Date.now() < expiresAt,
      ),
      take(1),
      takeUntil(timer(new Date(Math.min(expiresAt, Date.now() + maxNavigationMs)))),
    );
  }

  private loadNotice() {
    this.choice.set({ kind: 'hidden' });
    this.http
      .get<unknown>(this.measurementPath(), measurementRequestOptions)
      .pipe(
        catchError(() => of(null)),
        takeUntilDestroyed(this.destroy),
      )
      .subscribe((response) => {
        if (
          hasCurrentExpiry(response) &&
          'notice' in response &&
          typeof response.notice === 'string' &&
          response.notice.trim().length > 0 &&
          'challenge' in response &&
          isToken(response.challenge)
        ) {
          this.choice.set({
            kind: 'available',
            notice: {
              text: response.notice,
              challenge: response.challenge,
              expiresAt: response.expiresAt,
              sessionScope:
                this.surface() === 'web' &&
                'sessionScope' in response &&
                typeof response.sessionScope === 'string' &&
                /^[a-f0-9-]{36}$/.test(response.sessionScope)
                  ? response.sessionScope
                  : undefined,
            },
          });
        }
      });
  }

  private readSession(scope?: string) {
    if (!scope) return null;
    try {
      const storage = this.document.defaultView?.sessionStorage;
      const saved = storage?.getItem(sessionStorageKey);
      if (!saved) return null;
      const session: unknown = JSON.parse(saved);
      if (
        !hasCurrentExpiry(session) ||
        !('scope' in session) ||
        !('handle' in session) ||
        !isToken(session.handle)
      ) {
        storage?.removeItem(sessionStorageKey);
        return null;
      }
      return session.scope === scope ? session.handle : null;
    } catch {
      return null;
    }
  }

  private storeSession(scope: string | undefined, handle: string | null, expiresAt: string | null) {
    if (!scope) return;
    try {
      const storage = this.document.defaultView?.sessionStorage;
      if (isToken(handle) && hasCurrentExpiry({ expiresAt })) {
        storage?.setItem(sessionStorageKey, JSON.stringify({ scope, handle, expiresAt }));
      } else if (this.readSession(scope)) {
        storage?.removeItem(sessionStorageKey);
      }
    } catch {
      // Recipients with storage disabled can still record an independent navigation.
    }
  }

  private measurementPath() {
    return (
      hostedBundlePath(this.reference()) +
      (this.surface() === 'viewer' ? '/pdf/measurement' : '/measurement')
    );
  }
}
