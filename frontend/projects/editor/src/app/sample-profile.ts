import { sampleResume } from 'resume-components';
import { fork, master, type Draft } from './workflow';
import type { Entry, Policy } from './profile-forms/records';

const resume = sampleResume();
const eligible: Policy = { visibility: 'Eligible', manualOnly: false };

// Rebuild tab-only entries from the public copy. No workspace IDs or saved records are used.
const entries: Entry[] = (resume.recordSections ?? []).flatMap(({ records }) =>
  records.map(({ kind, fields }, index) => {
    const values = kind === 'About' ? { displayName: resume.name, ...fields } : fields;
    return {
      id: kind + '-' + index,
      kind,
      fields: values,
      policies: Object.fromEntries(Object.keys(values).map((key) => [key, eligible])),
    };
  }),
);
export const sampleProfile = master(entries, 1);

export const examples: readonly Draft[] = [
  {
    ...fork(sampleProfile, 1, '.NET SDK Developer'),
    edits: {
      summary:
        'I build .NET SDKs and developer tools for accounting systems. I created TallyConnector to give C# developers typed access to Tally data.',
      project:
        'Used Roslyn incremental source generators to generate TDL reports and XML serializers at build time, removing runtime reflection and supporting Native AOT.',
      achievement:
        'Published and maintain TallyConnector packages with 24,000+ downloads on NuGet.',
    },
  },
  {
    ...fork(sampleProfile, 2, 'FinTech Systems Architect'),
    edits: {
      summary:
        'I combine three years of audit experience with software engineering to build local accounting tools, ledger integrations and SQL replication systems.',
      project:
        'Built TallyConnector to let .NET applications work with TallyPrime and Tally ERP 9 through typed C# models instead of raw XML.',
      achievement:
        'TallyConnector, my open-source accounting SDK, has reached 24,000+ NuGet downloads.',
    },
  },
];
