import {
  Component,
  computed,
  model,
  output,
  signal,
  inject,
  Injector,
  afterNextRender,
  ElementRef,
  type OnInit,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormRecord, ReactiveFormsModule } from '@angular/forms';
import { master, type Profile } from '../workflow';
import {
  catalog,
  caption,
  kinds,
  parents,
  privateField,
  dateErrors,
  duplicateKey,
  type Entry,
  type Kind,
} from './records';

@Component({
  imports: [ReactiveFormsModule],
  selector: 'app-profile-forms',
  styleUrl: './profile-forms.scss',
  templateUrl: './profile-forms.html',
})
export class ProfileForms implements OnInit {
  readonly profile = model.required<Profile>();
  readonly leave = output<void>();
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  protected readonly catalog = catalog;
  protected readonly kinds = kinds;
  protected readonly caption = caption;
  protected readonly parents = parents;
  protected readonly kind = signal<Kind>('About');
  protected readonly selected = signal('');
  protected readonly form = new FormRecord<FormControl<string>>({});
  protected readonly section = computed(() => catalog[this.kind()]);
  protected readonly entries = computed(() =>
    this.profile().entries.filter((e) => e.kind === this.kind()),
  );
  protected readonly current = computed(() => this.entries().find((e) => e.id === this.selected()));
  protected readonly parentOptions = computed(() =>
    this.profile().entries.filter((e) => parents[this.kind()]?.includes(e.kind)),
  );
  protected readonly children = computed(() =>
    this.profile().entries.filter((e) => e.parentId === this.selected()),
  );
  protected readonly errors = computed<Record<string, string>>(() => {
    const entry = this.current();
    return entry ? dateErrors(entry) : {};
  });
  protected readonly preview = computed(() =>
    this.section().fields.filter(
      (f) => !privateField(f.key) && this.current()?.fields[f.key]?.trim(),
    ),
  );
  protected readonly counts = computed(() => {
    const counts = new Map<Kind, number>();
    for (const entry of this.profile().entries)
      counts.set(entry.kind, (counts.get(entry.kind) ?? 0) + 1);
    return counts;
  });
  private readonly accepted = signal(new Set<string>());
  protected readonly duplicate = computed(() => {
    const entry = this.current();
    if (!entry) return '';
    const key = duplicateKey(entry);
    if (!key) return '';
    const matches = this.entries().filter((e) => duplicateKey(e) === key);
    const group = JSON.stringify([key, ...matches.map((e) => e.id)]);
    return matches.length > 1 && !this.accepted().has(group) ? group : '';
  });

  constructor() {
    this.form.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.record());
  }
  ngOnInit() {
    this.open('About', undefined, false);
  }
  protected keepBoth() {
    this.accepted.update((keys) => new Set([...keys, this.duplicate()]));
  }
  protected open(kind: Kind, id?: string, focus = true) {
    const entry = this.profile().entries.find((e) => e.kind === kind && (!id || e.id === id));
    this.kind.set(kind);
    this.selected.set(entry?.id ?? crypto.randomUUID());
    for (const name of Object.keys(this.form.controls))
      this.form.removeControl(name, { emitEvent: false });
    for (const field of catalog[kind].fields) {
      this.form.addControl(
        field.key,
        new FormControl(entry?.fields[field.key] ?? '', { nonNullable: true }),
        { emitEvent: false },
      );
    }
    if (parents[kind])
      this.form.addControl(
        'parentId',
        new FormControl(entry?.parentId ?? '', { nonNullable: true }),
        { emitEvent: false },
      );
    this.form.markAsPristine();
    this.form.markAsUntouched();
    if (focus)
      afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('h2')?.focus(), {
        injector: this.injector,
      });
  }
  protected add(kind: Kind, parentId?: string) {
    const entry: Entry = { kind, id: crypto.randomUUID(), fields: {}, parentId };
    this.put(entry);
    this.open(kind, entry.id);
  }
  private record() {
    const { parentId, ...values } = this.form.getRawValue();
    const fields = Object.fromEntries(Object.entries(values).filter(([, value]) => value !== ''));
    this.put({ id: this.selected(), kind: this.kind(), fields, parentId: parentId || undefined });
  }
  private put(entry: Entry) {
    this.profile.update((profile) => {
      const entries = profile.entries.some((e) => e.id === entry.id)
        ? profile.entries.map((e) => (e.id === entry.id ? entry : e))
        : [...profile.entries, entry];
      return master(entries, profile.version + 1);
    });
  }
}
