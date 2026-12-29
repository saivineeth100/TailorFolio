import printFixture from '../fixtures/print-v1.json' with { type: 'json' };
import componentFixture from '../fixtures/components-v1.json' with { type: 'json' };
import versions from '../backend/src/TailorFolio.ResumeEngine/Designs/starter-layouts.json' with { type: 'json' };

const scripts = {
  latin: ['Engineering delivery', 'Documented release decisions', 'Reviewed build outcomes'],
  devanagari: [printFixture.pages[0][1], printFixture.pages[1][2], '\u092d\u093e\u0937\u093e'],
  telugu: [printFixture.pages[1][1], '\u0c2a\u0c28\u0c3f', '\u0c24\u0c46\u0c32\u0c41\u0c17\u0c41'],
  mixed: [printFixture.pages[0][2], printFixture.pages[1][1], printFixture.pages[1][2]],
};
const paperSizes = ['a4', 'letter'];
// Match the gallery while older versions remain resolvable by saved drafts.
export const layouts = [
  ...new Map(
    versions.toSorted((a, b) => a.version - b.version).map((entry) => [entry.id, entry]),
  ).values(),
];
const layoutIds = layouts.map(({ id }) => id);

export const baseCases = layoutIds.flatMap((layout) =>
  paperSizes.flatMap((paper) => Object.keys(scripts).map((script) => ({ layout, paper, script }))),
);

export const boundaryCases = [
  { layout: 'single-column', paper: 'a4', script: 'mixed', boundary: 'serif-fallback' },
  { layout: 'sidebar', paper: 'letter', script: 'latin', boundary: 'long-link' },
  { layout: 'single-column', paper: 'letter', script: 'mixed', boundary: 'oversized-paragraph' },
  { layout: 'sequential-columns', paper: 'a4', script: 'telugu', boundary: 'optional-section' },
];

const length = (value) => ({ $type: 'length', value, unit: 1 });
const font = (id) => ({ $type: 'font', face: { id, version: 1 } });
const color = (hex) => ({ $type: 'color', hex });

export function approvedBundle({ layout, paper, script, boundary }) {
  const [heading, work, summary] = scripts[script];
  const face = font(boundary === 'serif-fallback' ? 'serif' : 'sans');
  const destinations = [];

  function element(handle, role, { children = [], style = {}, ...rest } = {}) {
    return {
      handle,
      role,
      children,
      ...rest,
      style: { BodyFont: face, HeadingFont: face, ...style },
    };
  }

  const paragraph = (handle, text) => element(handle, 'Text', { text });
  const title = (handle, text, level = 2) => element(handle, 'Heading', { text, level });
  const group = (handle, children, presentation) =>
    element(handle, 'Group', { children, presentation });
  const section = (handle, text, children) =>
    element(handle, 'Section', {
      style: { SectionGap: length(4) },
      children: [title(handle + '-heading', text), ...children],
    });

  function experience(variant, presentation) {
    const identity = group(
      variant + '-identity',
      [
        title(variant + '-title', variant + ' ' + heading, 3),
        paragraph(variant + '-employer', 'Engineering team'),
      ],
      variant === 'Compact' ? 'WrappingRow' : 'Stack',
    );
    identity.style.ItemGap = length(3);
    return element(variant, 'Article', {
      presentation,
      variant: variant.toLowerCase(),
      children: [
        group(variant + '-header', [identity], 'SpacedRow'),
        paragraph(variant + '-detail', work),
      ],
      style: { RuleColor: color('#116451'), ItemGap: length(4) },
    });
  }

  function link(handle, label, url) {
    destinations.push({ handle: handle + '-slot', destination: url });
    return element(handle, 'Link', {
      text: label,
      link: handle + '-slot',
      style: { LinkColor: color('#09594a') },
    });
  }

  const project = componentFixture.project;
  const address =
    boundary === 'long-link' ? project.links + '/' + 'release'.repeat(35) : project.links;
  const story =
    boundary === 'oversized-paragraph'
      ? Array.from({ length: 230 }, (_, index) => 'Milestone ' + index + ' ' + work + '.').join(' ')
      : summary;
  const main = [
    section('experience', 'Experience', [
      experience('Standard', 'Record'),
      experience('Compact', 'Record'),
      experience('Timeline', 'Timeline'),
    ]),
    section('projects', 'Projects', [
      // Approved semantic leaves for the shared synthetic heading, text and link recipe.
      group(
        'custom',
        [
          title('custom-heading', project.name, 3),
          paragraph('custom-text', story),
          link('custom-link', boundary === 'long-link' ? address : project.caption, address),
        ],
        'Stack',
      ),
    ]),
  ];
  const supporting = [
    element('skills', 'Section', {
      style: { SectionGap: length(4) },
      children: [
        title('skills-heading', 'Skills'),
        element('tag', 'Article', { presentation: 'Tag', children: [paragraph('tag-text', work)] }),
      ],
    }),
    ...(boundary === 'optional-section'
      ? []
      : [section('continued', 'Additional work', [paragraph('optional-text', summary)])]),
  ];

  const { recipe } = layouts.find((entry) => entry.id === layout);
  const content =
    recipe.layout === 'SingleColumn'
      ? [...main, ...supporting]
      : [
          element('columns', 'Columns', {
            style: { ColumnGap: length(4) },
            children: [
              element('main', 'Column', { weight: recipe.regions[0].weight, children: main }),
              element('supporting', recipe.layout === 'Sidebar' ? 'Sidebar' : 'Column', {
                weight: recipe.regions[1].weight,
                children: supporting,
              }),
            ],
          }),
        ];

  return {
    formatVersion: 1,
    document: {
      root: element('root', 'Document', {
        children: [
          element('page', 'Page', {
            children: [title('document-heading', heading, 1), ...content],
          }),
        ],
      }),
      page: { Paper: { $type: 'paper', size: paperSizes.indexOf(paper) } },
      destinations,
    },
  };
}
