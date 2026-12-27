import { fork, master } from './workflow';
import type { Entry, Kind, Policy } from './profile-forms/records';

const eligible: Policy = { visibility: 'Eligible', manualOnly: false };
function entry(kind: Kind, fields: Record<string, string>): Entry {
  return {
    id: kind,
    kind,
    fields,
    policies: Object.fromEntries(Object.keys(fields).map((key) => [key, eligible])),
  };
}

export const sampleProfile = master(
  [
    entry('About', { displayName: 'Example applicant', summary: 'I develop accounting tools.' }),
    entry('Project', { name: 'Ledger SDK', overview: 'Built a typed ledger SDK.' }),
    entry('Achievement', { text: 'Published the SDK on a public registry.' }),
    entry('Education', { credential: 'Example qualification' }),
  ],
  1,
);

export const exampleDraft = {
  ...fork(sampleProfile, 1, 'SDK Developer'),
  edits: {
    summary: 'I build SDKs for accounting systems.',
    project: 'Created typed import and validation APIs.',
    achievement: 'Released the SDK on a public registry.',
  },
};
