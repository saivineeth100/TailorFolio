import {
  recordSectionTitle,
  type RecordSection,
  type ResolvedRecord,
} from './records/present-record';
import type { ResumeContent } from './resume-page/resume-page';

function section(
  kind: ResolvedRecord['kind'],
  ...items: ResolvedRecord['fields'][]
): RecordSection {
  return {
    heading: recordSectionTitle(kind),
    records: items.map((fields) => ({ kind, version: 1, variant: 'compact', fields })),
  };
}

/** Public copy only. Both applications bundle these fields without an account check. */
export function sampleResume(): ResumeContent {
  return {
    name: 'Sai Vineeth Tallapudi',
    email: '',
    sections: [],
    recordSections: [
      section('About', {
        headline: 'Full Stack Developer & FinTech Systems Architect',
        location: 'Hyderabad, India',
        summary:
          'I founded Accounting Companion and created TallyConnector. I build .NET tools that let developers query accounting records, reconcile ledgers and sync Tally data with SQL databases. My approach draws on three years of audit and tax work.',
      }),
      section(
        'Contact',
        {
          website: 'https://accountingcompanion.com/',
          social: 'https://github.com/saivineeth100',
        },
        {
          social: 'https://www.linkedin.com/in/saivineeth/',
        },
      ),
      section(
        'Skill',
        {
          label: 'Languages and backend',
          example:
            'C#, Python, TypeScript, SQL, TDL, .NET, ASP.NET Core, Entity Framework Core, Django',
        },
        {
          label: 'Web, desktop and mobile',
          example: 'Angular, React, WinUI 3, WPF, Electron, .NET MAUI, Flutter',
        },
        {
          label: 'Data and accounting',
          example:
            'PostgreSQL, SQL Server, MySQL, SQLite, Power BI, TallyPrime, ERPNext, GST, ZATCA e-invoicing',
        },
      ),
      section(
        'Employment',
        {
          title: 'Founder & Principal Full-Stack Architect',
          employer: 'Accounting Companion',
          start: '2022-04',
          ongoing: 'true',
          overview:
            'Built local accounting tools for developers and auditors. Designed a query system that retrieves only the requested Tally fields, reducing XML payloads by 95%.',
        },
        {
          title: 'Independent Full-Stack Developer & FinTech Systems Consultant',
          employer: 'Upwork & direct clients',
          start: '2021-04',
          ongoing: 'true',
          overview:
            'Delivered 33+ client projects, including Saudi e-invoicing software and two-way ERP integrations built with Django and React.',
        },
        {
          title: 'CA Articled Assistant',
          employer: 'N Tatia & Associates',
          start: '2017-07',
          end: '2020-07',
          overview:
            'Conducted statutory, internal and tax audits. Automated audit schedules and GST reconciliation with Excel VBA, cutting preparation time by over 60%.',
        },
      ),
      section(
        'Project',
        {
          name: 'TallyConnector',
          overview:
            'Created an open-source .NET SDK that maps TallyPrime and Tally ERP 9 XML responses to typed C# models. Roslyn source generators produce TDL reports and XML serializers at build time.',
          links: 'https://github.com/Accounting-Companion/TallyConnector',
        },
        {
          name: 'Tally Companion (TACOM)',
          overview:
            'Built a local REST API and an MCP server with 27 tools for querying financial records and auditing trial balances without sending books off the device.',
          links: 'https://tacom.accountingcompanion.com/',
        },
        {
          name: 'SyncTally',
          overview:
            'Built an incremental sync engine that copies over 1,000 records per second from Tally to PostgreSQL, SQL Server, MySQL or SQLite.',
          links: 'https://synctally.accountingcompanion.com/',
        },
        {
          name: 'ERPNextDotNet and developer extensions',
          overview:
            'Built a .NET client for the ERPNext REST API and VS Code extensions for TDL and Frappe developers.',
        },
      ),
      section('Achievement', {
        text: 'TallyConnector packages have been downloaded more than 24,000 times on NuGet.',
      }),
      section(
        'Certification',
        {
          credential: 'Financial Business Accounting and MIS Reports',
          issuer: 'Tally Education and Distribution Services Pvt. Ltd.',
          issued: '2024-05',
        },
        {
          credential: 'Google IT Automation with Python Professional Certificate',
          issuer: 'Google',
          issued: '2020-09',
        },
        {
          credential: 'Getting Started with Google Gemini API',
          issuer: 'Google DeepMind',
          issued: '2026-05',
        },
      ),
      section('Education', {
        credential: 'CA IPCC & 3-Year Audit Articleship',
        institution: 'The Institute of Chartered Accountants of India (ICAI)',
        start: '2017',
        end: '2020',
      }),
    ],
  };
}
