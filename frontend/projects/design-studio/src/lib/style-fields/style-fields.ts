import { Component, computed, input, output } from '@angular/core';
import type { StyleMap, StyleValue } from 'resume-components';
import { nameFor, type VersionKey } from '../design';

type Control =
  | { key: string; type: 'color' | 'font' | 'underline' }
  | {
      key: string;
      type: 'length' | 'number';
      min: number;
      max: number;
      step: number;
      unit?: number;
    }
  | { key: string; type: 'paper' | 'orientation' | 'bullet'; choices: readonly string[] };

const style: readonly Control[] = [
  ...['Accent', 'Surface', 'BodyColor', 'HeadingColor', 'LinkColor', 'MutedColor', 'RuleColor'].map(
    (key): Control => ({ key, type: 'color' }),
  ),
  { key: 'BodyFont', type: 'font' },
  { key: 'HeadingFont', type: 'font' },
  { key: 'BodySize', type: 'length', min: 4, max: 96, step: 0.5, unit: 1 },
  { key: 'HeadingSize', type: 'length', min: 4, max: 96, step: 0.5, unit: 1 },
  { key: 'BodyWeight', type: 'number', min: 100, max: 900, step: 100 },
  { key: 'HeadingWeight', type: 'number', min: 100, max: 900, step: 100 },
  { key: 'LineHeight', type: 'number', min: 1, max: 3, step: 0.05 },
  ...['ItemGap', 'SectionGap', 'ColumnGap', 'BlockInset', 'BorderRadius'].map((key): Control => ({
    key,
    type: 'length',
    min: 0,
    max: 120,
    step: 0.5,
    unit: 0,
  })),
  { key: 'RuleWidth', type: 'length', min: 0, max: 120, step: 0.5, unit: 1 },
  { key: 'BulletMarker', type: 'bullet', choices: ['Disc', 'Circle', 'Square'] },
  { key: 'LinkDecoration', type: 'underline' },
];

const page: readonly Control[] = [
  { key: 'Paper', type: 'paper', choices: ['A4', 'Letter'] },
  { key: 'Orientation', type: 'orientation', choices: ['Portrait', 'Landscape'] },
  ...[
    'MarginTop',
    'MarginRight',
    'MarginBottom',
    'MarginLeft',
    'HeaderReserve',
    'FooterReserve',
  ].map((key): Control => ({ key, type: 'length', min: 0, max: 297, step: 0.5, unit: 0 })),
];

@Component({
  selector: 'tf-style-fields',
  templateUrl: './style-fields.html',
  styleUrl: './style-fields.scss',
})
export class StyleFields {
  readonly tokens = input<StyleMap>({});
  readonly fonts = input<readonly VersionKey[]>([]);
  readonly scope = input<'style' | 'page'>('style');
  readonly allowed = input<readonly string[] | null>(null);
  readonly valuesChange = output<StyleMap>();
  protected readonly controls = computed(() => {
    const controls = this.scope() === 'page' ? page : style;
    const allowed = this.allowed();
    return allowed ? controls.filter(({ key }) => allowed.includes(key)) : controls;
  });
  protected readonly nameFor = nameFor;
  protected readonly prefix = 'style-' + crypto.randomUUID() + '-';

  protected value(value: StyleValue | undefined) {
    switch (value?.$type) {
      case 'color':
        return value.hex;
      case 'font':
        return value.face.id;
      case 'number':
      case 'length':
        return value.value;
      case 'paper':
        return value.size;
      case 'orientation':
        return value.orientation;
      case 'bullet':
        return value.marker;
      case 'underline':
        return String(value.enabled);
      default:
        return '';
    }
  }

  protected change(control: Control, input: string) {
    if (!input) {
      this.reset(control.key);
      return;
    }
    const value = Number(input);
    switch (control.type) {
      case 'color':
        if (/^#[0-9A-F]{6}$/i.test(input)) this.set(control.key, { $type: 'color', hex: input });
        break;
      case 'font': {
        const face = this.fonts().find((font) => font.id === input);
        if (face) this.set(control.key, { $type: 'font', face });
        break;
      }
      case 'length':
      case 'number':
        if (!Number.isFinite(value) || value < control.min || value > control.max) break;
        if (control.type === 'length') {
          this.set(control.key, { $type: 'length', value, unit: control.unit ?? 0 });
        } else if (control.step !== 100 || value % 100 === 0) {
          this.set(control.key, { $type: 'number', value });
        }
        break;
      case 'paper':
        this.set(control.key, { $type: 'paper', size: value });
        break;
      case 'orientation':
        this.set(control.key, { $type: 'orientation', orientation: value });
        break;
      case 'bullet':
        this.set(control.key, { $type: 'bullet', marker: value });
        break;
      case 'underline':
        this.set(control.key, { $type: 'underline', enabled: input === 'true' });
        break;
    }
  }

  protected reset(key: string) {
    const remaining = { ...this.tokens() };
    delete remaining[key];
    this.valuesChange.emit(remaining);
  }

  private set(key: string, value: StyleValue) {
    this.valuesChange.emit({ ...this.tokens(), [key]: value });
  }
}
