import { Observable } from 'rxjs';

const minimumVisibleMs = 1_000;

export function viewerPageVisibility(canvas: HTMLCanvasElement, document: Document) {
  return new Observable<void>((subscriber) => {
    const view = document.defaultView;
    if (!view || !view.IntersectionObserver || !view.ResizeObserver) return;

    let observer: IntersectionObserver | undefined;
    let pending: number | undefined;
    let enoughVisible = false;

    const cancel = () => {
      if (pending === undefined) return;
      view.clearTimeout(pending);
      pending = undefined;
    };
    const check = () => {
      if (document.visibilityState !== 'visible' || !enoughVisible) {
        cancel();
        return;
      }
      if (pending === undefined) {
        pending = view.setTimeout(() => {
          pending = undefined;
          if (enoughVisible && document.visibilityState === 'visible') subscriber.next();
        }, minimumVisibleMs);
      }
    };
    const observe = () => {
      observer?.disconnect();
      enoughVisible = false;
      cancel();
      const page = canvas.getBoundingClientRect();
      const pageArea = page.width * page.height;
      const viewportArea =
        document.documentElement.clientWidth * document.documentElement.clientHeight;
      if (pageArea <= 0 || viewportArea <= 0) return;

      // On a small screen use half the viewport area when the page cannot fit.
      const threshold = Math.min(pageArea, viewportArea) / (2 * pageArea);
      const current = new view.IntersectionObserver(
        ([entry]) => {
          if (observer !== current) return;
          enoughVisible = !!entry?.isIntersecting && entry.intersectionRatio >= threshold;
          check();
        },
        { threshold },
      );
      observer = current;
      observer.observe(canvas);
    };

    const resize = new view.ResizeObserver(observe);
    resize.observe(canvas);
    view.addEventListener('resize', observe);
    document.addEventListener('visibilitychange', check);
    observe();
    return () => {
      cancel();
      observer?.disconnect();
      resize.disconnect();
      view.removeEventListener('resize', observe);
      document.removeEventListener('visibilitychange', check);
    };
  });
}
