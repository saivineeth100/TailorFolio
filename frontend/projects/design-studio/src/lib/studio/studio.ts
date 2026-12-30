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
  untracked,
  viewChild,
} from '@angular/core';
import { DocumentPreview, type DocumentElement, type StyleMap } from 'resume-components';
import {
  ComponentAuthoring,
  type ComponentWrite,
} from '../component-authoring/component-authoring';
import { SectionPlacement } from './section-placement';
import { StyleFields } from '../style-fields/style-fields';
import {
  designRows,
  moveDesignNode,
  nameFor,
  previewDiagnostic,
  updateNode,
  type DesignItem,
  type DesignNode,
  type DraftDesign,
  type LayoutTrial,
  type PlacementReview,
  type RecordChoice,
  type StudioLibrary,
  type StudioPreview,
  type StudioWording,
  type WordingChange,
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
  imports: [SectionPlacement, ComponentAuthoring, StyleFields, DocumentPreview],
  templateUrl: './studio.html',
  styleUrl: './studio.scss',
  host: { '[class.mobile-preview]': 'mobilePreview()' },
})
export class Studio {
  readonly design = input.required<DraftDesign>();
  readonly styleTarget = input<{ item: string } | null>(null);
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
  readonly wording = input<StudioWording>();
  readonly editField = output<WordingChange>();
  readonly saveWording = output<void>();
  readonly discardWording = output<void>();
  readonly componentDirty = output<boolean>();
  protected readonly building = signal(false);
  protected readonly componentQuery = signal('');
  protected readonly visibleTiles = computed(() =>
    this.componentTiles().filter((tile) =>
      tile.name.toLowerCase().includes(this.componentQuery().trim().toLowerCase()),
    ),
  );
  protected newComponent() {
    this.author()?.edit();
  }

  private readonly author = viewChild(ComponentAuthoring);
  protected readonly custom = computed(() =>
    this.library().components.find((entry) => entry.id === this.selected()?.component),
  );
  protected readonly savedTile = computed(() => {
    const saved = this.savedComponent();
    if (!saved || saved.archived) return;
    return this.componentTiles().find(
      (tile) =>
        tile.key === this.componentKey(saved.id, saved.version) && tile.targets.has(this.active()),
    );
  });
  protected openBuilder() {
    this.settingsHidden.set(false);
    this.tab.set('Components');
    this.mobilePreview.set(false);
    afterNextRender(() => this.author()?.edit(this.custom()), { injector: this.injector });
  }
  protected exitBuilder() {
    // Switching tabs destroys the builder before its dirty-state effect can run.
    this.componentDirty.emit(false);
    const node = this.selected();
    if (node) {
      this.inspect(node.id);
      this.propertyView.set('Component');
    } else this.showLayouts();
  }
  readonly saveBeforeText = input(false);
  readonly trialChange = output<DraftDesign>();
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
  protected readonly placement = viewChild(SectionPlacement);
  protected readonly trialPaper = viewChild<DocumentPreview>('trialPaper');
  protected readonly mobilePreview = signal(false);
  protected readonly tab = signal<'Layout' | 'Themes' | 'Components'>('Layout');
  protected readonly active = signal('');
  protected readonly panels = ['Sections', 'Blocks', 'Layouts'] as const;
  protected readonly panel = signal<(typeof this.panels)[number]>('Sections');
  protected readonly query = signal('');
  protected readonly inspecting = signal(false);
  protected closeProperties() {
    this.inspecting.set(false);
    this.active.set('');
    afterNextRender(
      () => {
        const button = this.tools()
          ?.nativeElement.closest('.tools')
          ?.querySelector<HTMLButtonElement>('.segments [aria-pressed=true]');
        button?.focus();
      },
      { injector: this.injector },
    );
  }
  protected readonly propertyViews = ['Content', 'Style', 'Component'] as const;
  protected readonly propertyView = signal<'Content' | 'Style' | 'Component'>('Style');
  protected readonly editingKey = signal('');
  protected readonly writing = computed(() => !!this.wording()?.pending);
  protected readonly contentFields = computed(() => {
    const item = this.selectedItem();
    const fields = this.wording()?.fields.filter((field) => field.item === item?.id) ?? [];
    return this.fieldKeys().flatMap((key) => fields.filter((field) => field.key === key));
  });
  protected readonly childBlocks = computed(() =>
    this.selected()?.component === 'section'
      ? this.rows()
          .filter((row) => row.parent?.id === this.active() && row.node.item)
          .map((row) => row.node)
      : [],
  );
  protected readonly hasContent = computed(
    () => this.contentFields().length > 0 || this.childBlocks().length > 0,
  );

  protected focusField(key: string) {
    this.editingKey.set(key);
    this.revealSelection();
  }

  // Substitute only plain, directly bound fragments. Keep formatted captions and links intact.
  protected readonly livePreview = computed(() => {
    const preview = this.preview();
    if (!preview || !this.writing()) return preview;
    const edits = (this.wording()?.fields ?? []).filter(
      (field) => field.editable && field.value !== field.saved,
    );
    const replacements = new Map(
      preview.ownerReferences.flatMap(({ handle, field }) => {
        const edit = edits.find((e) => e.item === field?.item.value && e.key === field.key.value);
        return edit ? [[handle, edit] as const] : [];
      }),
    );
    function replace(node: DocumentElement): DocumentElement {
      const edit = replacements.get(node.handle);
      if (edit && node.role !== 'Link' && node.text === edit.saved.trim())
        return { ...node, text: edit.value || ' ' };
      if (!node.children.length) return node;
      const children = node.children.map(replace);
      return children.some((child, i) => child !== node.children[i]) ? { ...node, children } : node;
    }
    return { ...preview, owner: { ...preview.owner, root: replace(preview.owner.root) } };
  });
  private readonly tools = viewChild<ElementRef<HTMLElement>>('toolPanel');
  protected readonly sectionId = computed(() => {
    let node = this.selected();
    while (node) {
      const parent = this.parents().get(node.id);
      if (
        node.component === 'section' ||
        (node.item && parent && ['stack', 'column', 'sidebar'].includes(parent.component))
      )
        return node.id;
      node = parent;
    }
    return '';
  });
  protected readonly closedBranches = signal<ReadonlySet<string>>(new Set());
  protected readonly settingsHidden = signal(false);
  protected readonly clean = signal(false);
  protected readonly zoom = signal(100);
  protected readonly inlineHandle = signal('');
  private readonly inlineInput = viewChild<ElementRef<HTMLTextAreaElement>>('inlineInput');
  protected readonly inlineField = computed(() =>
    this.contentFields().find((field) => field.key === this.focusedKey() && field.editable),
  );
  protected backgroundClick(event: PointerEvent) {
    if (
      event.button !== 0 ||
      !this.selected() ||
      this.writing() ||
      this.tab() !== 'Layout' ||
      !(event.target instanceof Element) ||
      event.target.closest('button,textarea,select,input,a')
    )
      return;
    this.active.set('');
    this.settingsHidden.set(false);
    this.inspecting.set(false);
    this.tab.set('Components');
  }
  protected startInline(handle: string) {
    if (this.saveBeforeText() || window.matchMedia('(max-width: 58rem)').matches) return;
    this.inspectPreview(handle);
    if (!this.inlineField()) return;
    this.inlineHandle.set(handle);
    afterNextRender(() => this.inlineInput()?.nativeElement.focus({ preventScroll: true }), {
      injector: this.injector,
    });
  }
  protected toggleBranch(id: string) {
    const next = new Set(this.closedBranches());
    if (!next.delete(id)) next.add(id);
    this.closedBranches.set(next);
  }
  protected readonly trail = computed(() => {
    const path: DesignNode[] = [];
    for (let node = this.selected(); node; node = this.parents().get(node.id)) path.unshift(node);
    return path;
  });
  protected readonly visibleRows = computed(() => {
    const query = this.query().trim().toLowerCase();
    return query
      ? this.rows().filter(({ node }) => this.nodeTitle(node).toLowerCase().includes(query))
      : this.rows().filter(({ parent }) => {
          for (let node = parent; node; node = this.parents().get(node.id))
            if (this.closedBranches().has(node.id)) return false;
          return true;
        });
  });

  protected showLayouts() {
    this.settingsHidden.set(false);
    this.tab.set('Layout');
    this.active.set('');
    this.inspecting.set(false);
    this.switchPanel('Sections');
  }

  protected switchPanel(panel: (typeof this.panels)[number]) {
    this.panel.set(panel);
    if (panel === 'Layouts') this.inspecting.set(false);
    this.query.set('');
    this.tools()?.nativeElement.scrollTo?.({ top: 0 });
    this.revealSelection();
  }

  protected followMove(id: string) {
    if (this.panel() === 'Layouts') this.panel.set('Sections');
    this.tab.set('Layout');
    if (this.active() !== id) this.propertyView.set('Style');
    this.editingKey.set('');
    this.active.set(id);
    this.focusedKey.set('');
    this.revealSelection();
  }

  private revealSelection() {
    const open = new Set(this.closedBranches());
    for (const node of this.trail().slice(0, -1)) open.delete(node.id);
    if (open.size !== this.closedBranches().size) this.closedBranches.set(open);
    afterNextRender(
      () => {
        const tools = this.tools()?.nativeElement;
        const row = tools?.querySelector('.current, .tree [aria-pressed="true"]');
        if (tools && row) this.reveal(tools, row);
        this.revealPreview();
      },
      { injector: this.injector },
    );
  }

  private revealPreview() {
    const pane = this.previewPanel()?.nativeElement;
    const target = pane?.querySelector('.selected-text') ?? pane?.querySelector('.highlighted');
    if (!pane || !target) return;
    if (window.matchMedia('(max-width: 58rem)').matches) {
      if (this.mobilePreview()) target.scrollIntoView?.({ block: 'center' });
    } else this.reveal(pane, target);
  }

  // Scroll only the owning pane so the other two stay anchored.
  private reveal(pane: HTMLElement, target: Element) {
    const bounds = pane.getBoundingClientRect();
    const item = target.getBoundingClientRect();
    const inset = 12;
    if (item.top < bounds.top + inset || item.bottom > bounds.bottom - inset)
      pane.scrollTop += item.top - bounds.top - Math.max(inset, (bounds.height - item.height) / 2);
  }
  protected readonly toolsHidden = signal(false);
  protected readonly dragged = signal<DesignNode | null>(null);
  protected readonly focusedKey = signal('');
  protected readonly collapsed = signal(false);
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
  protected readonly currentTrialSaved = computed(
    () =>
      this.library().templates.find((entry) => entry.id === this.layoutTrial()?.design.template?.id)
        ?.saved,
  );
  protected readonly trialUnplaced = computed(() => {
    const trial = this.layoutTrial();
    return trial?.design.nodes.filter((node) => trial.design.unplaced.includes(node.id)) ?? [];
  });
  // A text-only draft has no measurable page until its first item is placed.
  protected readonly needsInitialPlacement = computed(() => {
    const design = this.layoutTrial()?.design;
    return (
      !!design &&
      this.trialUnplaced().length > 0 &&
      design.nodes.every((node) => !node.placement || design.unplaced.includes(node.id)) &&
      design.nodes.some((node) => ['stack', 'column', 'sidebar'].includes(node.component))
    );
  });
  protected readonly trialStyles = computed(
    () => this.layoutTrial()?.review.filter(({ reason }) => reason.endsWith('StyleChanged')) ?? [],
  );

  private readonly trialKey = computed(
    () => this.layoutTrial()?.design.template?.id ?? this.layoutTrial()?.name,
  );

  constructor() {
    effect(() => {
      const preview = this.preview();
      if (preview && !this.previewPending() && untracked(this.active))
        afterNextRender(() => this.revealPreview(), { injector: this.injector });
    });
    effect(() => {
      const target = this.styleTarget();
      if (!target) return;
      const row = untracked(() => this.rows().find(({ node }) => node.item === target.item));
      if (!row) return;
      this.tab.set('Layout');
      this.mobilePreview.set(false);
      untracked(() => {
        this.inspect(row.node.id);
        this.propertyView.set('Style');
      });
    });
    effect(() => {
      if (!this.trialKey()) return;
      this.collapsed.set(false);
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
    const selected = this.layoutTrial()?.design.template;
    if (selected && selected.id !== this.pickedTemplate()) {
      this.pickedTemplate.set(selected.id);
      this.templateName.set(this.layoutTrial()?.name ?? '');
      this.templateTheme.set(false);
    }
    if (apply && hasUnplaced) this.panel.set('Sections');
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
    target?.scrollIntoView?.({ block: 'start' });
  }

  protected inspect(id: string, key = '') {
    this.settingsHidden.set(false);
    this.inlineHandle.set('');
    this.tab.set('Layout');
    this.mobilePreview.set(false);
    this.query.set('');
    if (this.panel() === 'Layouts') this.panel.set('Sections');
    this.inspecting.set(true);
    this.editingKey.set('');
    this.focusedKey.set(key);
    this.active.set(id);
    this.propertyView.set(
      this.hasContent() && (!this.saveBeforeText() || key) ? 'Content' : 'Style',
    );
    if (!this.sectionId()) this.panel.set('Blocks');
    this.revealSelection();
    afterNextRender(
      () => {
        const heading = this.properties()?.nativeElement;
        if (!heading || this.inlineHandle()) return;
        heading.closest('.properties')?.querySelector('.inspector-body')?.scrollTo?.({ top: 0 });
        if (window.matchMedia('(max-width: 58rem)').matches) this.focusPanel(heading);
        else heading.focus({ preventScroll: true });
      },
      { injector: this.injector },
    );
  }

  protected selectTool(view: string, navigation: HTMLElement) {
    this.settingsHidden.set(false);
    this.inspecting.set(false);
    this.toolsHidden.set(false);
    this.tab.set(view === 'Themes' ? 'Themes' : view === 'Components' ? 'Components' : 'Layout');
    this.mobilePreview.set(false);
    afterNextRender(
      () => {
        const studio = navigation.parentElement;
        if (studio && studio.getBoundingClientRect().top < 0)
          studio.scrollIntoView({ block: 'start' });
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
        if (opening) {
          this.focusPanel(this.previewPanel()?.nativeElement);
          this.revealPreview();
        } else view?.scrollTo({ top: this.toolsScroll });
      },
      { injector: this.injector },
    );
  }

  protected readonly rows = computed(() => designRows(this.design(), this.design().root));
  protected readonly selected = computed(() =>
    this.design().nodes.find((node) => node.id === this.active()),
  );
  protected readonly selectedItem = computed(() =>
    this.items().find((item) => item.id === this.selected()?.item),
  );
  protected readonly fieldKeys = computed(() => {
    const keys = this.selectedItem()?.fields ?? [];
    const key = this.focusedKey();
    return keys.includes(key) ? [key, ...keys.filter((value) => value !== key)] : keys;
  });
  protected readonly parentNode = computed(() => this.parents().get(this.active()));
  protected readonly variants = computed(() => this.recordChoice(this.selected())?.variants ?? []);
  private readonly parents = computed(
    () => new Map(this.rows().map(({ node, parent }) => [node.id, parent])),
  );
  protected readonly stylingSection = computed(() => {
    let node = this.selected();
    while (node) {
      if (node.component === 'section') return node;
      node = this.parents().get(node.id);
      if (node?.item) return undefined;
    }
    return undefined;
  });
  protected readonly sectionRecord = computed(() => {
    const section = this.stylingSection();
    if (!section) return undefined;
    const selected = this.styleRecord(this.selected());
    if (selected) return selected;
    const current = section.sectionDefault?.component;
    if (current) {
      return this.library().records.find(
        (record) => record.component === current.id && record.componentVersion === current.version,
      );
    }
    return designRows(this.design(), section.id)
      .map(({ node }) => this.styleRecord(node))
      .find((record) => record && record.variants.length > 0);
  });
  protected readonly inheritedChoice = computed(() => {
    const node = this.selected();
    const choice = this.stylingSection()?.sectionDefault;
    return (
      this.variants().find(
        ({ id }) => choice?.component.id === node?.component && choice?.variant === id,
      ) ?? this.variants()[0]
    );
  });
  protected readonly previewNodes = computed(
    () =>
      new Map(
        this.preview()?.ownerReferences.flatMap(({ handle, node }) =>
          node && this.parents().has(node.value) ? [[handle, node.value] as const] : [],
        ),
      ),
  );
  protected readonly previewHighlight = computed(() => {
    const root = this.preview()?.owner.root;
    const selected = this.active();
    const nodes = this.previewNodes();
    const container = (element: DocumentElement): string | undefined => {
      if (
        nodes.get(element.handle) === selected &&
        (element.role === 'Article' || element.role === 'Section')
      )
        return element.handle;
      for (const child of element.children) {
        const handle = container(child);
        if (handle) return handle;
      }
      return undefined;
    };
    const handle =
      (root && container(root)) ??
      [...this.previewButtons().keys()].find((candidate) => nodes.get(candidate) === selected);
    const highlights = new Set(handle ? [handle] : []);
    const key = this.editingKey() || this.focusedKey();
    if (key) {
      const field = this.preview()?.ownerReferences.find(
        (ref) => ref.node?.value === selected && ref.field?.key.value === key,
      );
      if (field) highlights.add(field.handle);
    }
    return highlights;
  });
  protected readonly previewButtons = computed(() => {
    const labels = new Map<string, string>();
    const root = this.preview()?.owner.root;
    const visit = (element: DocumentElement) => {
      if (element.text && this.previewNodes().has(element.handle)) {
        labels.set(element.handle, 'Style');
      }
      element.children.forEach(visit);
    };
    if (root) visit(root);
    return labels;
  });

  private recordChoice(node?: DesignNode) {
    return this.library().records.find(
      (record) =>
        record.component === node?.component && record.componentVersion === node?.componentVersion,
    );
  }

  private styleRecord(node?: DesignNode) {
    const native = this.recordChoice(node);
    if (native || !node?.item) return native;
    const item = this.items().find(({ id }) => id === node.item);
    return this.library().records.find((record) => record.kind === item?.kind);
  }

  protected resetBlockStyle(node: DesignNode) {
    if (this.recordChoice(node)) {
      if (node.variant) this.patchNode(node.id, { variant: null });
      return;
    }
    const record = this.styleRecord(node);
    if (record) this.component(node, this.componentKey(record.component, record.componentVersion));
  }

  protected canResetBlockStyle(node: DesignNode) {
    return !!node.variant || (!this.recordChoice(node) && !!this.styleRecord(node));
  }

  protected changeSectionStyle(section: DesignNode, record: RecordChoice, variant: string) {
    if (variant && !record.variants.some((option) => option.id === variant)) return;
    this.patchNode(section.id, {
      sectionDefault: variant
        ? { component: { id: record.component, version: record.componentVersion }, variant }
        : null,
    });
  }

  protected inspectPreview(handle: string) {
    const id = this.previewNodes().get(handle);
    if (!id) return;
    this.tab.set('Layout');
    this.mobilePreview.set(false);
    const field = this.preview()?.ownerReferences.find((ref) => ref.handle === handle)?.field;
    this.inspect(id, field?.key.value);
  }

  protected readonly currentStyleLabel = computed(() => {
    const node = this.selected();
    if (!node) return '';
    const variant = node.item
      ? (this.variants().find(({ id }) => id === node.variant) ?? this.inheritedChoice())
      : this.sectionRecord()?.variants.find(({ id }) => id === node.sectionDefault?.variant);
    return (
      variant?.label ?? this.allowedComponents().find(({ id }) => id === node.component)?.name ?? ''
    );
  });
  protected readonly blockScopeLabel = computed(
    () => this.styleRecord(this.selected())?.styleScopeLabel || 'This block',
  );
  protected readonly styleControls = computed(() => {
    const node = this.selected();
    if (!node?.item && node?.component !== 'section') return null;
    const typography = [
      'LinkColor',
      'LinkDecoration',
      'MutedColor',
      'BodyFont',
      'BodyColor',
      'BodySize',
      'BodyWeight',
      'LineHeight',
      'HeadingFont',
      'HeadingColor',
      'HeadingSize',
      'HeadingWeight',
    ];
    if (node.component === 'section') return [...typography, 'SectionGap'];
    const variant = this.variants().find(({ id }) => id === node.variant) ?? this.inheritedChoice();
    return [
      ...typography,
      'ItemGap',
      'BlockInset',
      'BorderRadius',
      ...(variant?.hasRule ? ['RuleColor', 'RuleWidth'] : []),
    ];
  });
  protected readonly allowedComponents = computed(() => this.compatible(this.selected()));
  private compatible(node?: DesignNode) {
    const item = this.items().find((entry) => entry.id === node?.item);
    if (!item?.kind || !node?.placement) return [];
    const choices = this.library()
      .records.filter((record) => record.kind === item.kind)
      .map((record) => ({
        id: record.component,
        version: record.componentVersion,
        name: record.name,
      }));
    if (!node.children.length) {
      for (const custom of this.library().components) {
        if (
          custom.archived ||
          custom.definition.recordKind.toLowerCase() !== item.kind.toLowerCase()
        )
          continue;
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
  }
  protected readonly draggingComponent = signal('');
  protected readonly componentTiles = computed(() => {
    const tiles = new Map<string, { name: string; targets: Set<string> }>();
    for (const { node } of this.rows()) {
      if (!node.placement) continue;
      for (const choice of this.compatible(node)) {
        const key = this.componentKey(choice.id, choice.version);
        const tile = tiles.get(key) ?? { name: choice.name, targets: new Set<string>() };
        tile.targets.add(node.id);
        tiles.set(key, tile);
      }
    }
    return [...tiles].map(([key, tile]) => ({ key, ...tile }));
  });
  protected readonly dropHandles = computed(() => {
    const key = this.draggingComponent();
    const handles = new Set<string>();
    if (key) {
      const targets = this.componentTiles().find((tile) => tile.key === key)?.targets;
      for (const [handle, id] of this.previewNodes()) if (targets?.has(id)) handles.add(handle);
    }
    return handles;
  });
  protected applyTile(key: string, id: string) {
    this.draggingComponent.set('');
    const node = this.rows().find((entry) => entry.node.id === id)?.node;
    if (
      !node ||
      this.writing() ||
      !this.componentTiles().some((tile) => tile.key === key && tile.targets.has(id))
    )
      return;
    this.inspect(id);
    this.propertyView.set('Component');
    if (this.componentKey(node.component, node.componentVersion) !== key) this.component(node, key);
  }
  protected readonly designTheme = computed(() => {
    const current = this.design().theme;
    return current
      ? this.library().themes.find(
          (item) => item.id === current.id && item.version === current.version,
        )
      : undefined;
  });

  protected blockType(node: DesignNode) {
    const custom = this.library().components.find((entry) => entry.id === node.component);
    const record = this.library().records.find(
      (entry) =>
        entry.component === node.component && entry.componentVersion === node.componentVersion,
    );
    return custom
      ? custom.definition.name + ' / v' + node.componentVersion
      : (record?.name ?? nameFor(node.labelKey ?? node.component));
  }

  protected nodeTitle(node: DesignNode) {
    const label = this.blockType(node);
    const item = node.item ? this.itemNames()[node.item] : undefined;
    return item ? item + ' / ' + label : label;
  }

  protected setDesign(patch: Partial<DraftDesign>) {
    this.designChange.emit({ ...this.design(), ...patch });
  }

  protected patchNode(id: string, patch: Partial<DesignNode>) {
    this.designChange.emit(updateNode(this.design(), id, patch));
  }

  protected dropBlock(event: DragEvent, parent: DesignNode | undefined, target: DesignNode) {
    const source = this.dragged();
    if (!source || !parent || this.parents().get(source.id) !== parent) return;
    event.preventDefault();
    this.dragged.set(null);
    const children = [...parent.children];
    const from = children.findIndex((edge) => edge.node === source.id);
    const to = children.findIndex((edge) => edge.node === target.id);
    if (from < 0 || to < 0 || from === to) return;
    const range = children.slice(Math.min(from, to), Math.max(from, to) + 1);
    if (range.some((edge) => edge.slot !== children[from].slot)) return;
    children.splice(to, 0, ...children.splice(from, 1));
    this.patchNode(parent.id, { children });
    this.inspect(source.id);
  }

  protected move(parent: DesignNode, node: DesignNode, offset: number, control: HTMLElement) {
    const children = moveDesignNode(parent, node.id, offset);
    if (!children) return;
    this.followMove(node.id);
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
    const choice = this.compatible(node).find(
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

  protected chooseTemplate(id: string) {
    this.pickedTemplate.set(id);
    this.templateTheme.set(false);
    const saved = this.library().templates.find((item) => item.id === id);
    if (saved) this.templateName.set(saved.name);
    if (saved && !saved.hasSuggestedTheme) this.tryLayout();
  }

  protected tryLayout() {
    const template = this.picked();
    if (template)
      this.tryTemplate.emit({
        template,
        applyTheme: template.hasSuggestedTheme && this.templateTheme(),
      });
  }

  protected compareLayout(template: StudioTemplate) {
    if (this.layoutTrial()?.design.template?.id === template.id) return;
    this.tryTemplate.emit({ template, applyTheme: false });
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
