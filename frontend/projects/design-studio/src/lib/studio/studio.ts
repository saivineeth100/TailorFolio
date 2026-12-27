import {
  afterNextRender,
  Component,
  computed,
  effect,
  type ElementRef,
  inject,
  Injector,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { DocumentPreview, type StyleMap } from 'resume-components';
import {
  ComponentAuthoring,
  type ComponentWrite,
} from '../component-authoring/component-authoring';
import { StyleFields } from '../style-fields/style-fields';
import {
  designRows,
  moveDesignNode,
  nameFor,
  placeDesignNode,
  previewDiagnostic,
  updateNode,
  type DesignItem,
  type DesignNode,
  type DraftDesign,
  type LayoutTrial,
  type PlacementReview,
  type StudioLibrary,
  type StudioPreview,
  type StudioTemplate,
  type VersionKey,
} from '../design';

export interface NamedWrite {
  readonly name: string;
  readonly previous?: VersionKey;
}

export interface ThemeWrite extends NamedWrite {
  readonly tokens: StyleMap;
}

@Component({
  selector: 'tf-studio',
  imports: [ComponentAuthoring, StyleFields, DocumentPreview],
  templateUrl: './studio.html',
  styleUrl: './studio.scss',
  host: { '[class.mobile-preview]': 'mobilePreview()' },
})
export class Studio {
  readonly design = input.required<DraftDesign>();
  readonly items = input.required<readonly DesignItem[]>();
  readonly itemNames = input<Readonly<Record<string, string>>>({});
  readonly library = input.required<StudioLibrary>();
  readonly review = input<readonly PlacementReview[]>([]);
  readonly preview = input<StudioPreview | null>(null);
  readonly previewMessage = input('');
  readonly previewPending = input(false);
  readonly layoutTrial = input<LayoutTrial | null>(null);
  readonly savedComponent = input<StudioLibrary['components'][number] | null>(null);
  readonly comparison = input<StudioLibrary['components'][number] | null>(null);
  readonly readComponent = output<VersionKey>();
  readonly designChange = output<DraftDesign>();
  readonly tryTemplate = output<{ template: StudioTemplate; applyTheme: boolean }>();
  readonly applyTemplate = output<void>();
  readonly cancelTemplate = output<void>();
  readonly saveTemplate = output<NamedWrite>();
  readonly saveTheme = output<ThemeWrite>();
  readonly saveComponent = output<ComponentWrite>();

  private readonly injector = inject(Injector);
  private readonly previewPanel = viewChild<ElementRef<HTMLElement>>('previewPanel');
  private readonly layoutGallery = viewChild<ElementRef<HTMLElement>>('layoutGallery');
  private readonly placementHeading = viewChild<ElementRef<HTMLElement>>('placementHeading');
  private readonly properties = viewChild<ElementRef<HTMLHeadingElement>>('properties');
  private toolsScroll = 0;
  protected readonly trialPaper = viewChild<DocumentPreview>('trialPaper');
  protected readonly mobilePreview = signal(false);
  protected readonly tab = signal<'Layout' | 'Themes' | 'Components'>('Layout');
  protected readonly active = signal('');
  protected readonly pickedTemplate = signal('');
  protected readonly templateName = signal('');
  protected readonly templateTheme = signal(false);
  protected readonly themeName = signal('');
  protected readonly themeTokens = signal<StyleMap>({});
  protected readonly editedTheme = signal<VersionKey | undefined>(undefined);
  protected readonly themeReady = computed(
    () => !!this.themeName().trim() && Object.keys(this.themeTokens()).length > 0,
  );
  protected readonly nameFor = nameFor;
  protected readonly diagnostics = computed(() => [
    ...new Set(this.preview()?.diagnostics.map(({ code }) => previewDiagnostic(code))),
  ]);

  protected readonly picked = computed(() =>
    this.library().templates.find((template) => template.id === this.pickedTemplate()),
  );
  protected readonly currentLayout = computed(() => {
    const key = this.design().template;
    return this.library().templates.find(({ id }) => id === key?.id);
  });
  protected readonly hasSamples = computed(() =>
    this.library().templates.some((template) => !!template.sample),
  );
  protected readonly trialUnplaced = computed(() => {
    const trial = this.layoutTrial();
    return trial?.design.nodes.filter((node) => trial.design.unplaced.includes(node.id)) ?? [];
  });
  protected readonly trialStyles = computed(
    () => this.layoutTrial()?.review.filter(({ reason }) => reason.endsWith('StyleChanged')) ?? [],
  );

  constructor() {
    effect(() => {
      if (!this.layoutTrial()) return;
      this.mobilePreview.set(true);
      afterNextRender(() => this.focusPanel(this.previewPanel()?.nativeElement), {
        injector: this.injector,
      });
    });
  }

  protected isCurrent(template: VersionKey) {
    const current = this.design().template;
    return current?.id === template.id && current.version === template.version;
  }

  protected styleChange(review: PlacementReview) {
    if (review.reason === 'PageStyleChanged') return 'This layout changes custom page settings.';
    const node = this.layoutTrial()?.design.nodes.find(({ id }) => id === review.node);
    return node
      ? 'Block style changes for ' + this.nodeTitle(node) + '.'
      : 'A block style changes.';
  }

  protected finishTrial(apply: boolean) {
    const hasUnplaced = this.trialUnplaced().length > 0;
    if (apply) this.applyTemplate.emit();
    else this.cancelTemplate.emit();
    this.mobilePreview.set(false);
    afterNextRender(
      () => {
        const target = apply && hasUnplaced ? this.placementHeading() : this.layoutGallery();
        this.focusPanel(target?.nativeElement);
      },
      { injector: this.injector },
    );
  }

  private focusPanel(target?: HTMLElement) {
    target?.focus({ preventScroll: true });
    target?.scrollIntoView({ block: 'start' });
  }

  protected inspect(id: string) {
    this.active.set(id);
    afterNextRender(
      () => {
        const heading = this.properties()?.nativeElement;
        heading?.focus({ preventScroll: true });
        heading?.scrollIntoView({ block: 'start' });
      },
      { injector: this.injector },
    );
  }

  protected togglePreview(navigation: HTMLElement) {
    const view = navigation.ownerDocument.defaultView;
    const opening = !this.mobilePreview();
    if (opening) this.toolsScroll = view?.scrollY ?? 0;
    this.mobilePreview.set(opening);
    afterNextRender(
      () => {
        if (opening) navigation.parentElement?.scrollIntoView({ block: 'start' });
        else view?.scrollTo({ top: this.toolsScroll });
      },
      { injector: this.injector },
    );
  }

  protected readonly rows = computed(() => designRows(this.design(), this.design().root));
  protected readonly selected = computed(() =>
    this.design().nodes.find((node) => node.id === this.active()),
  );
  protected readonly unplaced = computed(() =>
    this.design().unplaced.flatMap((id) => {
      const node = this.design().nodes.find((node) => node.id === id);
      return node ? [node] : [];
    }),
  );
  protected readonly selectedItem = computed(() =>
    this.items().find((item) => item.id === this.selected()?.item),
  );
  protected readonly variants = computed(() => {
    const node = this.selected();
    return (
      this.library().records.find(
        (record) =>
          record.component === node?.component &&
          record.componentVersion === node?.componentVersion,
      )?.variants ?? []
    );
  });
  protected readonly allowedComponents = computed(() => {
    const item = this.selectedItem();
    if (!item || !this.selected()?.placement || !item.kind) return [];
    const choices = this.library()
      .records.filter((record) => record.kind === item.kind)
      .map((record) => ({
        id: record.component,
        version: record.componentVersion,
        name: record.name,
      }));
    if (!this.selected()?.children.length) {
      for (const custom of this.library().components) {
        if (custom.archived || custom.definition.recordKind !== item.kind) continue;
        if (
          custom.definition.blocks.every((block) =>
            Object.values(block.slots).every((binding) => item.fields.includes(binding.field)),
          )
        ) {
          choices.push({ id: custom.id, version: custom.version, name: custom.definition.name });
        }
      }
    }
    return choices;
  });
  protected readonly targets = computed(() =>
    this.rows()
      .map(({ node }) => node)
      .filter((node) => ['stack', 'column', 'sidebar'].includes(node.component)),
  );

  protected readonly designTheme = computed(() => {
    const current = this.design().theme;
    return current
      ? this.library().themes.find(
          (item) => item.id === current.id && item.version === current.version,
        )
      : undefined;
  });

  protected nodeTitle(node: DesignNode) {
    const custom = this.library().components.find((entry) => entry.id === node.component);
    const record = this.library().records.find(
      (entry) =>
        entry.component === node.component && entry.componentVersion === node.componentVersion,
    );
    const label = custom
      ? custom.definition.name + ' / v' + node.componentVersion
      : (record?.name ?? nameFor(node.labelKey ?? node.component));
    const item = node.item ? this.itemNames()[node.item] : undefined;
    return item ? item + ' / ' + label : label;
  }

  protected setDesign(patch: Partial<DraftDesign>) {
    this.designChange.emit({ ...this.design(), ...patch });
  }

  protected patchNode(id: string, patch: Partial<DesignNode>) {
    this.designChange.emit(updateNode(this.design(), id, patch));
  }

  protected move(parent: DesignNode, node: DesignNode, offset: number, control: HTMLElement) {
    const children = moveDesignNode(parent, node.id, offset);
    if (!children) return;
    this.patchNode(parent.id, { children });
    // A DOM move can drop native focus even when Angular reuses the button.
    requestAnimationFrame(() => control.focus({ preventScroll: true }));
  }

  protected canMove(parent: DesignNode, node: DesignNode, offset: number) {
    return !!moveDesignNode(parent, node.id, offset);
  }

  protected componentKey(id: string, version: number) {
    return id + '@' + version;
  }

  protected component(node: DesignNode, key: string) {
    const choice = this.allowedComponents().find(
      (component) => this.componentKey(component.id, component.version) === key,
    );
    if (choice)
      this.patchNode(node.id, {
        component: choice.id,
        componentVersion: choice.version,
        variant: null,
      });
  }

  protected includesComponent(node: DesignNode) {
    return this.allowedComponents().some(
      (choice) => choice.id === node.component && choice.version === node.componentVersion,
    );
  }

  protected moveToUnplaced(parent: DesignNode, node: DesignNode) {
    this.designChange.emit({
      ...updateNode(this.design(), parent.id, {
        children: parent.children.filter((edge) => edge.node !== node.id),
      }),
      unplaced: [...this.design().unplaced, node.id],
    });
  }

  protected place(node: DesignNode, parent: string) {
    const target = this.targets().find((item) => item.id === parent);
    if (!target) return;
    this.designChange.emit(placeDesignNode(this.design(), node.id, target));
    this.active.set(node.id);
  }

  protected describeReview(node: DesignNode) {
    switch (this.review().find((item) => item.node === node.id)?.reason) {
      case 'IncompatibleComponent':
        return 'The layout component could not use this selection.';
      case 'ExtraPlacement':
        return 'Another placement of this item is already in the layout.';
      default:
        return 'Choose a location for this item.';
    }
  }

  protected chooseTemplate(id: string) {
    this.pickedTemplate.set(id);
    this.templateTheme.set(false);
    const saved = this.library().templates.find((item) => item.id === id);
    if (saved) this.templateName.set(saved.name);
  }

  protected tryLayout() {
    const template = this.picked();
    if (template)
      this.tryTemplate.emit({
        template,
        applyTheme: template.hasSuggestedTheme && this.templateTheme(),
      });
  }

  protected saveLayout(asVersion: boolean) {
    const name = this.templateName().trim();
    if (!name) return;
    const previous = asVersion ? this.previousTemplate() : undefined;
    if (!asVersion || previous) this.saveTemplate.emit({ name, previous });
  }

  protected previousTemplate() {
    const template = this.picked();
    return template?.saved ? template : undefined;
  }

  protected selectTheme(id: string, node?: DesignNode) {
    const choice = this.library().themes.find((item) => item.id === id);
    const preset = choice ? { id: choice.id, version: choice.version } : null;
    if (node)
      this.patchNode(node.id, {
        scope: preset ? { preset, replace: node.scope?.replace ?? false } : null,
      });
    else this.setDesign({ theme: preset });
  }

  protected editTheme(id: string) {
    const saved = this.library().themes.find((item) => item.id === id);
    this.themeName.set(saved?.name ?? '');
    this.themeTokens.set(saved?.tokens ?? {});
    this.editedTheme.set(saved);
  }

  protected saveThemeVersion(asVersion: boolean) {
    const name = this.themeName().trim();
    if (this.themeReady()) {
      this.saveTheme.emit({
        name,
        tokens: this.themeTokens(),
        previous: asVersion ? this.editedTheme() : undefined,
      });
    }
  }
}
