import { DOCUMENT } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  computed,
  DestroyRef,
  ElementRef,
  effect,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import type { PDFDocumentLoadingTask, PDFDocumentProxy, RenderTask } from 'pdfjs-dist';
import { catchError, EMPTY, firstValueFrom, switchMap, take, takeUntil, timer } from 'rxjs';
import { hostedBundlePath, hostedReference } from '../hosted-reference';
import {
  MeasurementChoice,
  measurementRequestOptions,
  type MeasurementConsent,
} from '../measurement-choice/measurement-choice';
import { viewerPageVisibility } from './viewer-page-visibility';

const canvasLimit = 1600;

@Component({
  selector: 'app-hosted-pdf',
  imports: [MeasurementChoice],
  host: { '(document:visibilitychange)': 'visibility()' },
  templateUrl: './hosted-pdf.html',
  styleUrl: './hosted-pdf.scss',
})
export class HostedPdf {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly document = inject(DOCUMENT);
  private readonly viewerConsent = signal<MeasurementConsent | null>(null);
  private readonly reportedPages = new Set<number>();
  private readonly destroy = inject(DestroyRef);
  private readonly canvas = viewChild<ElementRef<HTMLCanvasElement>>('canvas');
  private loading?: PDFDocumentLoadingTask;
  private pdf?: PDFDocumentProxy;
  private rendering?: RenderTask;
  private generation = 0;
  protected readonly reference = signal('');
  protected readonly busy = signal(false);
  protected readonly ready = signal(false);
  protected readonly measurementReferences = signal<readonly string[]>([]);
  protected readonly status = signal('');
  protected readonly page = signal(1);
  protected readonly total = signal(0);
  protected readonly text = signal('');
  protected readonly links = signal<readonly string[]>([]);
  protected readonly allowedDownload = signal(false);
  protected readonly downloadConsent = signal<MeasurementConsent | null>(null);
  protected readonly downloadPath = computed(() =>
    this.allowedDownload() ? '/viewer/' + this.reference() + '/download' : null,
  );

  constructor() {
    this.destroy.onDestroy(() => this.reset());
    effect((onCleanup) => {
      const consent = this.viewerConsent();
      const canvas = this.canvas()?.nativeElement;
      const page = this.page();
      const reference = this.reference();
      if (
        !consent ||
        !canvas ||
        !this.ready() ||
        this.reportedPages.has(page) ||
        Date.now() >= consent.expiresAt
      )
        return;

      const report = viewerPageVisibility(canvas, this.document)
        .pipe(
          take(1),
          switchMap(() =>
            this.http.post<void>(
              hostedBundlePath(reference) + '/pdf/measurement/page-visible',
              { proof: consent.proof, page },
              measurementRequestOptions,
            ),
          ),
          takeUntil(timer(new Date(consent.expiresAt))),
          catchError(() => EMPTY),
        )
        .subscribe(() => this.reportedPages.add(page));
      onCleanup(() => report.unsubscribe());
    });
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroy)).subscribe((params) => {
      this.reset();
      const reference = params.get('reference');
      this.reference.set(hostedReference(reference) ? reference : '');
      this.page.set(1);
      void this.show(1);
    });
  }

  protected prepareDownload(proof: HTMLInputElement, intent: HTMLInputElement) {
    const consent = this.downloadConsent();
    proof.value = consent && Date.now() < consent.expiresAt ? consent.proof : '';
    intent.value = proof.value ? (globalThis.crypto?.randomUUID?.() ?? '') : '';
  }

  protected startViewerMeasurement(consent: MeasurementConsent | null) {
    this.viewerConsent.set(consent);
  }

  protected visibility() {
    if (!document.hidden && this.ready() && !this.busy()) void this.show(this.page());
  }

  protected jump(event: Event, number: string) {
    event.preventDefault();
    void this.show(Number(number));
  }

  protected async show(number: number) {
    if (
      this.busy() ||
      !Number.isInteger(number) ||
      number < 1 ||
      (this.total() > 0 && number > this.total())
    )
      return;
    const reference = this.reference();
    if (!reference) {
      this.status.set('This PDF share is unavailable.');
      return;
    }
    const generation = ++this.generation;
    this.busy.set(true);
    this.ready.set(false);
    this.allowedDownload.set(false);
    this.status.set('Loading PDF page...');
    try {
      const access = await firstValueFrom(
        this.http
          .get<{ allowDownload: boolean }>(hostedBundlePath(reference) + '/pdf')
          .pipe(takeUntilDestroyed(this.destroy)),
      );
      if (this.generation !== generation) return;
      if (typeof access?.allowDownload !== 'boolean')
        throw new Error('Invalid PDF access response');
      if (!this.pdf) {
        const { getDocument, GlobalWorkerOptions } = await import('pdfjs-dist');
        if (this.generation !== generation) return;
        GlobalWorkerOptions.workerSrc = '/pdfjs/pdf.worker.min.mjs';
        this.loading = getDocument({
          url: '/viewer/' + reference + '/file',
          wasmUrl: '/pdfjs/wasm/',
          disableStream: true,
          disableAutoFetch: true,
          enableXfa: false,
        });
        const pdf = await this.loading.promise;
        if (this.generation !== generation) return;
        this.pdf = pdf;
      }
      const page = await this.pdf.getPage(number);
      if (this.generation !== generation) return;
      const canvas = this.canvas()?.nativeElement;
      if (!canvas) throw new Error('PDF page surface is unavailable');
      const base = page.getViewport({ scale: 1 });
      const viewport = page.getViewport({
        scale: Math.min(2, canvasLimit / Math.max(base.width, base.height)),
      });
      canvas.width = Math.ceil(viewport.width);
      canvas.height = Math.ceil(viewport.height);
      this.rendering = page.render({ canvas, viewport });
      const [text, annotations] = await Promise.all([
        page.getTextContent(),
        page.getAnnotations(),
        this.rendering.promise,
      ]);
      if (this.generation !== generation) return;
      this.text.set(text.items.map((item) => ('str' in item ? item.str : '')).join(' '));
      this.links.set([
        ...new Set(
          annotations
            .map((annotation: unknown) => this.link(annotation))
            .filter((url): url is string => url !== null),
        ),
      ]);
      this.allowedDownload.set(access.allowDownload);
      this.total.set(this.pdf.numPages);
      this.page.set(number);
      this.ready.set(true);
      this.measurementReferences.set([reference]);
      this.status.set('Page ' + number + ' of ' + this.total());
    } catch (error: unknown) {
      if (this.generation !== generation) return;
      this.reset();
      this.status.set(
        error instanceof HttpErrorResponse && error.status === 404
          ? 'This PDF share is unavailable.'
          : 'Could not load the shared PDF.',
      );
    } finally {
      if (this.generation === generation) this.busy.set(false);
    }
  }

  protected linkLabel(link: string) {
    const url = new URL(link);
    const match = /^\/l\/pdf\/([^/]+)\/[^/]+$/.exec(url.pathname);
    return match && url.origin === this.document.location.origin ? match[1] : link;
  }

  private reset() {
    this.generation++;
    this.rendering?.cancel();
    this.rendering = undefined;
    void this.loading?.destroy().catch(() => undefined);
    this.loading = undefined;
    this.pdf = undefined;
    this.ready.set(false);
    this.measurementReferences.set([]);
    this.viewerConsent.set(null);
    this.downloadConsent.set(null);
    this.reportedPages.clear();
    this.busy.set(false);
    this.allowedDownload.set(false);
    this.total.set(0);
    this.text.set('');
    this.links.set([]);
    const canvas = this.canvas()?.nativeElement;
    if (canvas) canvas.width = 0;
  }

  private link(annotation: unknown): string | null {
    if (
      !annotation ||
      typeof annotation !== 'object' ||
      !('url' in annotation) ||
      typeof annotation.url !== 'string'
    )
      return null;
    try {
      const url = new URL(annotation.url);
      return ['https:', 'http:', 'mailto:', 'tel:'].includes(url.protocol) ? url.href : null;
    } catch {
      return null;
    }
  }
}
