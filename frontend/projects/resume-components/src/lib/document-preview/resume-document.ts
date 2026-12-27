import {
  blockPresentations,
  semanticRoles,
  type DocumentElement,
  type ResumeDocument,
  type StyleMap,
  type StyleValue,
} from './document-preview';

const object = (value: unknown): value is Record<string, unknown> =>
  !!value && typeof value === 'object' && !Array.isArray(value);
const text = (value: unknown): value is string => typeof value === 'string';
const bool = (value: unknown): value is boolean => typeof value === 'boolean';
const numeric = (value: unknown): value is number =>
  typeof value === 'number' && Number.isFinite(value);
const integer = (value: unknown): value is number => numeric(value) && Number.isSafeInteger(value);
const version = (value: unknown): value is number => integer(value) && value > 0;
const missing = <T>(
  value: unknown,
  predicate: (value: unknown) => value is T,
): value is T | null | undefined => value == null || predicate(value);
const dictionary = <T>(
  value: unknown,
  predicate: (value: unknown) => value is T,
): value is Readonly<Record<string, T>> => object(value) && Object.values(value).every(predicate);

function style(value: unknown): value is StyleValue {
  if (!object(value)) return false;
  switch (value['$type']) {
    case 'color':
      return text(value['hex']) && /^#[a-f0-9]{6}$/i.test(value['hex']);
    case 'font':
      return (
        object(value['face']) && text(value['face']['id']) && version(value['face']['version'])
      );
    case 'length':
      return numeric(value['value']) && integer(value['unit']);
    case 'number':
      return numeric(value['value']);
    case 'paper':
      return integer(value['size']);
    case 'orientation':
      return integer(value['orientation']);
    case 'bullet':
      return integer(value['marker']);
    case 'underline':
      return bool(value['enabled']);
    case 'reference':
      return integer(value['token']);
    default:
      return false;
  }
}
export function isStyleMap(value: unknown): value is StyleMap {
  return dictionary(value, style);
}
function element(value: unknown, depth = 0): value is DocumentElement {
  return (
    depth < 64 &&
    object(value) &&
    text(value['handle']) &&
    semanticRoles.some((role) => role === value['role']) &&
    missing(value['text'], text) &&
    missing(value['link'], text) &&
    missing(value['level'], integer) &&
    missing(value['weight'], integer) &&
    missing(value['keepWithNext'], bool) &&
    missing(value['variant'], text) &&
    missing(value['presentation'], (candidate): candidate is (typeof blockPresentations)[number] =>
      blockPresentations.some((kind) => kind === candidate),
    ) &&
    isStyleMap(value['style']) &&
    Array.isArray(value['children']) &&
    value['children'].every((child: unknown) => element(child, depth + 1))
  );
}
export function isResumeDocument(value: unknown): value is ResumeDocument {
  return (
    object(value) &&
    element(value['root']) &&
    isStyleMap(value['page']) &&
    Array.isArray(value['destinations']) &&
    value['destinations'].every(
      (item: unknown) => object(item) && text(item['handle']) && text(item['destination']),
    )
  );
}
