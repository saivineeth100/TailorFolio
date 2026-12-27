import type { Account } from 'core';
import type {
  ComponentRecipe,
  DesignChild,
  DesignItem,
  DesignNode,
  DesignReference,
  DesignSnapshot,
  DraftDesign,
  LayoutCandidate,
  PlacementReview,
  PreviewField,
  SlotBinding,
  StudioComponent,
  StudioLibrary,
  StudioPreview,
  StudioTemplate,
  StudioTheme,
  VersionKey,
} from 'design-studio';
import {
  blockPresentations,
  semanticRoles,
  type DocumentElement,
  type ResumeDocument,
  type StyleMap,
  type StyleValue,
} from 'resume-components';
import { map } from 'rxjs';
import { guid, object } from '../profile-forms/storage';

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
const all = <T>(value: unknown, predicate: (value: unknown) => value is T): value is readonly T[] =>
  Array.isArray(value) && value.every(predicate);
const dictionary = <T>(
  value: unknown,
  predicate: (value: unknown) => value is T,
): value is Readonly<Record<string, T>> => object(value) && Object.values(value).every(predicate);

function key(value: unknown): value is VersionKey {
  return object(value) && text(value['id']) && version(value['version']);
}

function style(value: unknown): value is StyleValue {
  if (!object(value)) return false;
  switch (value['$type']) {
    case 'color':
      return text(value['hex']) && /^#[a-f0-9]{6}$/i.test(value['hex']);
    case 'font':
      return key(value['face']);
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
function styles(value: unknown): value is StyleMap {
  return dictionary(value, style);
}
function binding(value: unknown): value is Required<SlotBinding> {
  return recipeBinding(value) && bool(value.editable);
}
function recipeBinding(value: unknown): value is SlotBinding {
  return (
    object(value) &&
    text(value['field']) &&
    (value['editable'] === undefined || bool(value['editable']))
  );
}
function recipe(value: unknown): value is ComponentRecipe {
  return (
    object(value) &&
    value['schemaVersion'] === 1 &&
    text(value['name']) &&
    text(value['recordKind']) &&
    Array.isArray(value['blocks']) &&
    value['blocks'].every(
      (block: unknown) =>
        object(block) &&
        text(block['id']) &&
        version(block['version']) &&
        dictionary(block['slots'], recipeBinding),
    )
  );
}
function component(value: unknown): value is StudioComponent {
  return (
    object(value) &&
    guid(value['id']) &&
    version(value['version']) &&
    recipe(value['definition']) &&
    bool(value['archived'])
  );
}
function theme(value: unknown): value is StudioTheme {
  return object(value) && key(value) && text(value['name']) && styles(value['tokens']);
}
function named(value: unknown): value is VersionKey & { name: string } {
  return object(value) && key(value) && text(value['name']);
}
function template(value: unknown): value is StudioTemplate {
  return (
    object(value) &&
    named(value) &&
    bool(value['saved']) &&
    bool(value['hasSuggestedTheme']) &&
    missing(value['sample'], document)
  );
}
function library(value: unknown): value is StudioLibrary {
  return (
    object(value) &&
    all(value['templates'], template) &&
    all(value['themes'], theme) &&
    all(value['components'], component) &&
    all(value['fonts'], key) &&
    Array.isArray(value['records']) &&
    value['records'].every(
      (record: unknown) =>
        object(record) &&
        text(record['kind']) &&
        text(record['component']) &&
        version(record['componentVersion']) &&
        text(record['name']) &&
        Array.isArray(record['variants']) &&
        record['variants'].every(
          (choice: unknown) => object(choice) && text(choice['id']) && text(choice['label']),
        ) &&
        Array.isArray(record['primitives']) &&
        record['primitives'].every(
          (primitive: unknown) =>
            object(primitive) &&
            key(primitive) &&
            Array.isArray(primitive['slots']) &&
            primitive['slots'].every(
              (slot: unknown) =>
                object(slot) &&
                text(slot['name']) &&
                bool(slot['required']) &&
                all(slot['choices'], binding),
            ),
        ),
    )
  );
}
function child(value: unknown): value is DesignChild {
  return object(value) && text(value['node']) && missing(value['slot'], integer);
}
function node(value: unknown): value is DesignNode {
  if (!object(value)) return false;
  const scope = value['scope'];
  return (
    text(value['id']) &&
    text(value['component']) &&
    version(value['componentVersion']) &&
    all(value['children'], child) &&
    missing(value['item'], guid) &&
    missing(value['placement'], text) &&
    (value['fields'] == null || dictionary(value['fields'], text)) &&
    missing(value['variant'], text) &&
    missing(value['linkKey'], text) &&
    missing(value['labelKey'], text) &&
    missing(value['columnWeight'], integer) &&
    missing(value['overrides'], styles) &&
    (scope == null || (object(scope) && missing(scope['preset'], key) && bool(scope['replace'])))
  );
}
function design(value: unknown): value is DraftDesign {
  return (
    object(value) &&
    value['schema'] === 1 &&
    text(value['root']) &&
    all(value['nodes'], node) &&
    all(value['unplaced'], text) &&
    missing(value['template'], key) &&
    missing(value['theme'], key) &&
    missing(value['overrides'], styles) &&
    missing(value['pageOverrides'], styles) &&
    (value['captions'] === undefined ||
      (Array.isArray(value['captions']) &&
        value['captions'].every(
          (caption: unknown) =>
            object(caption) &&
            text(caption['placement']) &&
            text(caption['field']) &&
            missing(caption['text'], text) &&
            bool(caption['hidden']) &&
            bool(caption['locked']),
        )))
  );
}
function designItem(value: unknown): value is DesignItem {
  return (
    object(value) &&
    guid(value['id']) &&
    (value['kind'] === null || text(value['kind'])) &&
    all(value['fields'], text)
  );
}
function reference(value: unknown): value is DesignReference {
  return (
    object(value) &&
    guid(value['draft']) &&
    version(value['draftVersion']) &&
    integer(value['version']) &&
    value['version'] >= 0
  );
}
function snapshot(value: unknown): value is DesignSnapshot {
  return (
    object(value) &&
    reference(value['reference']) &&
    design(value['design']) &&
    all(value['items'], designItem)
  );
}
function placementReview(value: unknown): value is PlacementReview {
  return object(value) && text(value['node']) && text(value['reason']);
}
function layout(value: unknown): value is LayoutCandidate {
  return object(value) && design(value['design']) && all(value['review'], placementReview);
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
    styles(value['style']) &&
    Array.isArray(value['children']) &&
    value['children'].every((child: unknown) => element(child, depth + 1))
  );
}
export function document(value: unknown): value is ResumeDocument {
  return (
    object(value) &&
    element(value['root']) &&
    styles(value['page']) &&
    Array.isArray(value['destinations']) &&
    value['destinations'].every(
      (item: unknown) => object(item) && text(item['handle']) && text(item['destination']),
    )
  );
}
function preview(workspace: string, draft: string) {
  function field(value: unknown): value is PreviewField {
    return (
      object(value) &&
      object(value['item']) &&
      guid(value['item']['value']) &&
      object(value['item']['draft']) &&
      value['item']['draft']['workspace'] === workspace &&
      value['item']['draft']['value'] === draft &&
      object(value['key']) &&
      text(value['key']['value'])
    );
  }
  return (value: unknown): value is StudioPreview =>
    object(value) &&
    document(value['owner']) &&
    Array.isArray(value['ownerReferences']) &&
    value['ownerReferences'].every(
      (item: unknown) => object(item) && text(item['handle']) && missing(item['field'], field),
    ) &&
    Array.isArray(value['diagnostics']) &&
    value['diagnostics'].every(
      (item: unknown) => object(item) && text(item['code']) && missing(item['field'], field),
    );
}

function read<T>(predicate: (value: unknown) => value is T) {
  return map((value: unknown): T => {
    if (!predicate(value)) throw new Error('Unexpected design studio response');
    return value;
  });
}

export function studioApi(account: Account, workspace: string, draft: string) {
  return {
    open: () =>
      account.studio(workspace, 'draft', { draft }).pipe(
        read(snapshot),
        map((value) => {
          if (value.reference.draft !== draft) throw new Error('Unexpected draft design');
          return value;
        }),
      ),
    library: () => account.studio(workspace, 'library').pipe(read(library)),
    preview: (body: unknown) =>
      account.studio(workspace, 'preview', { draft }, body).pipe(read(preview(workspace, draft))),
    layout: (body: unknown) =>
      account.studio(workspace, 'layout', { draft }, body).pipe(read(layout)),
    writeDesign: (body: unknown) =>
      account.studio(workspace, 'design', { draft }, body).pipe(read(reference)),
    writeTemplate: (asset: string, body: unknown) =>
      account.studio(workspace, 'template', { draft, asset }, body).pipe(read(named)),
    writeTheme: (asset: string, body: unknown) =>
      account.studio(workspace, 'theme', { asset }, body).pipe(read(theme)),
    writeComponent: (asset: string, body: unknown) =>
      account.studio(workspace, 'component', { asset }, body).pipe(read(component)),
    readComponent: (asset: string, version: number) =>
      account.studio(workspace, 'component', { asset, version }).pipe(read(component)),
  };
}
