import { TestBed } from '@angular/core/testing';
import { presentRecord, type ResolvedRecord } from '../present-record';
import type { RecordKind } from '../record-definitions';
import { RecordBlock } from './record-block';

function render(record: ResolvedRecord): HTMLElement {
  const fixture = TestBed.createComponent(RecordBlock);
  fixture.componentRef.setInput('record', presentRecord(record));
  fixture.detectChanges();
  return fixture.nativeElement;
}

const examples = {
  About: { summary: 'Summary of my work' },
  Contact: { email: 'owner@example.invalid' },
  Employment: { title: 'Developer' },
  Achievement: { text: 'Reduced query time' },
  Education: { credential: 'BSc Mathematics' },
  Course: { title: 'Statistics' },
  Project: { name: 'Transit map' },
  Contribution: { text: 'Checked route data' },
  Skill: { label: 'PostgreSQL' },
  Language: { label: 'Telugu' },
  Certification: { credential: 'First aid certificate' },
  License: { credential: 'Electrical license' },
  Award: { title: 'Service award' },
  Publication: { title: 'Transit planning report' },
  Volunteering: { role: 'Mentor' },
  Custom: { text: 'Workshop organizer' },
} satisfies Record<RecordKind, Record<string, string>>;

it.each(Object.keys(examples) as RecordKind[])(
  'renders %s in both variants with the same content and collapses an empty record',
  (kind) => {
    const record: ResolvedRecord = { kind, version: 1, fields: examples[kind] };
    const standard = render(record);
    const compact = render({ ...record, variant: 'compact' });
    expect(standard.textContent).toContain(Object.values(examples[kind])[0]);
    expect(compact.textContent).toBe(standard.textContent);
    expect(compact.querySelector('.compact')).not.toBeNull();
    expect(presentRecord({ ...record, fields: {} })).toBeUndefined();
  },
);

it('preserves partial dates, individual bullets, and long multilingual text', () => {
  const overview = '<b>\u0c24\u0c46\u0c32\u0c41\u0c17\u0c41</b>'.repeat(200);
  const root = render({
    kind: 'Employment',
    version: 1,
    fields: {
      title: 'Platform engineer',
      employer: 'Example team',
      start: '2020',
      end: '2023-02',
      overview,
      responsibilities: 'First item\n\nSecond item',
      notes: 'Private note',
      evidence: 'Private evidence',
    },
  });
  expect(root.querySelector('h3')?.textContent).toBe('Platform engineer');
  expect(root.querySelector('b')).toBeNull();
  expect(root.textContent).toContain(overview);
  expect(root.textContent).not.toMatch(/Private note|Private evidence/);
  expect(Array.from(root.querySelectorAll('time'), (time) => time.dateTime)).toEqual([
    '2020',
    '2023-02',
  ]);
  expect(Array.from(root.querySelectorAll('li'), (li) => li.textContent)).toEqual([
    'First item',
    'Second item',
  ]);
});

it('pairs a project caption with its approved destination and omits an empty link group', () => {
  const input: ResolvedRecord = {
    kind: 'Project',
    version: 1,
    fields: {
      name: 'Transit map',
      links: 'https://example.invalid/demo\n//invalid',
      caption: '<Demo>',
    },
  };
  const link = render(input).querySelector('a');
  expect(link?.getAttribute('href')).toBe('https://example.invalid/demo');
  expect(link?.textContent).toBe('<Demo>');
  const missing = render({ ...input, fields: { ...input.fields, links: '//invalid' } });
  expect(missing.querySelector('.details')).toBeNull();
  expect(missing.textContent).not.toContain('<Demo>');
});

it('leaves unknown credential dates and links out and retains a repair for an incomplete record', () => {
  const root = render({
    kind: 'Certification',
    version: 1,
    fields: {
      credential: 'Certificate',
      expiry: '',
      verificationUrl: 'invalid',
      nonExpiring: 'false',
    },
  });
  expect(root.querySelector('.details')).toBeNull();
  expect(root.querySelector('a, time, img')).toBeNull();
  expect(root.textContent?.trim()).toBe('Certificate');
  expect(
    presentRecord({ kind: 'Contact', version: 1, fields: { label: 'Personal' } }),
  ).toBeUndefined();
  expect(
    presentRecord({ kind: 'Project', version: 2, fields: { name: 'Future' } }),
  ).toBeUndefined();
  expect(
    presentRecord({ kind: 'Project', version: 1, fields: { overview: 'Some content' } })?.repair,
  ).toBe('project name');
});
