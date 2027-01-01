import { guid, object } from '../profile-forms/storage';
import { measurementState, type MeasurementState } from './review-api';

// A document fragment number stays stable when the owner filters repeated destinations.
export function placementLabel(placement: string) {
  return placement.replace(/^fragment-(\d+)$/, 'Position $1');
}

export const coverageLabels = {
  TrackingOff: 'Measurement off',
  Unavailable: 'Measurement unavailable',
  Partial: 'Partial history',
  Covered: 'Covered',
  NoEligibleActivity: 'No eligible activity',
};

export const webMetrics = [
  ['pageRequests', 'Page requests'],
  ['pixelRequests', 'Pixel requests'],
  ['visibleNavigations', 'Visible navigations'],
  ['firstViews', 'First views'],
  ['repeatViews', 'Repeat views'],
  ['firstObservedViews', 'First observed views'],
] as const;

export const pdfMetrics = [
  ['viewerSessions', 'Viewer starts'],
  ['pagesShown', 'Distinct pages shown'],
  ['explicitDownloads', 'Explicit downloads'],
] as const;

export const linkMetrics = [
  ['requests', 'Requests'],
  ['webRequests', 'Web link requests'],
  ['pdfRequests', 'PDF link requests'],
  ['first', 'First clicks'],
  ['repeat', 'Repeat clicks'],
  ['firstObserved', 'First observed clicks'],
  ['automated', 'Suspected automated requests'],
  ['unknown', 'Unknown requests'],
] as const;

type MetricCounts<Metrics extends readonly (readonly [string, string])[]> = Readonly<
  Record<Metrics[number][0], number>
>;

export interface CopyCoverage {
  readonly distribution: string;
  readonly measurement: MeasurementState;
  readonly coverage: keyof typeof coverageLabels;
  readonly retainedFrom: string | null;
  readonly insufficientEvidence: boolean;
}

interface LinkResult {
  readonly distribution: string;
  readonly occurrence: string;
  readonly label: string;
  readonly placement: string;
  readonly host: string;
  readonly counts: MetricCounts<typeof linkMetrics>;
}

export interface EngagementReport {
  readonly asOf: string;
  readonly awaitingClassification: number;
  readonly distributions: readonly CopyCoverage[];
  readonly web: MetricCounts<typeof webMetrics>;
  readonly hostedPdf: MetricCounts<typeof pdfMetrics> & { readonly offlineOpens: null };
  readonly linkTotals: MetricCounts<typeof linkMetrics>;
  readonly links: readonly LinkResult[];
}

function count(value: unknown): value is number {
  return typeof value === 'number' && Number.isSafeInteger(value) && value >= 0;
}

function date(value: unknown): value is string {
  return typeof value === 'string' && Number.isFinite(Date.parse(value));
}

function metrics<T extends readonly (readonly [string, string])[]>(
  value: unknown,
  fields: T,
): value is MetricCounts<T> {
  return object(value) && fields.every(([field]) => count(value[field]));
}

function copy(value: unknown): value is CopyCoverage {
  return (
    object(value) &&
    guid(value['distribution']) &&
    measurementState(value['measurement']) &&
    typeof value['coverage'] === 'string' &&
    Object.hasOwn(coverageLabels, value['coverage']) &&
    (value['retainedFrom'] === null || date(value['retainedFrom'])) &&
    typeof value['insufficientEvidence'] === 'boolean'
  );
}

function link(value: unknown): value is LinkResult {
  return (
    object(value) &&
    guid(value['distribution']) &&
    guid(value['occurrence']) &&
    typeof value['label'] === 'string' &&
    typeof value['placement'] === 'string' &&
    typeof value['host'] === 'string' &&
    metrics(value['counts'], linkMetrics)
  );
}

export function engagementReport(value: unknown): EngagementReport {
  if (
    !object(value) ||
    !date(value['asOf']) ||
    !count(value['awaitingClassification']) ||
    !Array.isArray(value['distributions']) ||
    !value['distributions'].every(copy) ||
    !metrics(value['web'], webMetrics) ||
    !object(value['hostedPdf']) ||
    value['hostedPdf']['offlineOpens'] !== null ||
    !metrics(value['hostedPdf'], pdfMetrics) ||
    !metrics(value['linkTotals'], linkMetrics) ||
    !Array.isArray(value['links']) ||
    !value['links'].every(link)
  ) {
    throw new Error('Invalid engagement report');
  }
  return {
    asOf: value['asOf'],
    awaitingClassification: value['awaitingClassification'],
    distributions: value['distributions'],
    web: value['web'],
    hostedPdf: { ...value['hostedPdf'], offlineOpens: null },
    linkTotals: value['linkTotals'],
    links: value['links'],
  };
}
