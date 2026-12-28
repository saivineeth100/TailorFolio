# TailorFolio

## Project skills

Start with the [code map](docs/CODEMAP.md) to find a task's entry point, implementation and tests. Both skills link to Markdown directory trees that explain each file.

- Use [$tailor-folio](.agents/skills/tailor-folio/SKILL.md) for C#, ASP.NET Core, Identity, EF Core, MCP and backend workers.
- Use [$tailor-folio-angular](.agents/skills/tailor-folio-angular/SKILL.md) for Angular, TypeScript, the editor and resume rendering.
- Use both for changes that affect the API and its frontend consumers.
- Maintain the directory trees directly in Markdown in the same change as the code. Follow the [guide maintenance steps](docs/CODEMAP.md#update-a-guide) for additions, moves, deletions and changes in behavior. Do not generate the guides.

## Shared coding standards

Apply these rules to backend and frontend code, including tests and code reviews.

- **Readability.** Use descriptive domain names and small, focused functions. Replace unexplained numbers with named constants or configuration values that make the units clear. Remove dead code and commented-out implementations when changing the affected logic.
- **Repository text.** Use ASCII only in tracked text files, including source code, comments, UI copy, tests, scripts, configuration and documentation. Save as UTF-8 without a byte order mark (BOM). Spell `resume` without accents. Write `section` or `sections` in place of section signs. Use straight quotes and plain hyphens. Preserve Unicode in user data. Use language-specific escapes when tests need non-ASCII input.
- **Comments.** Explain non-obvious decisions, constraints and edge cases near the code they affect. For example, `// Access can be revoked during rendering, so recheck permission before publishing.` Skip comments that repeat the code. Update or remove stale comments when behavior changes.
- **Public APIs.** Use XML documentation in C# and JSDoc in TypeScript when callers need information beyond the signature. Document relevant preconditions, units, side effects and failure modes. Avoid repeating types the compiler already exposes.
- **Reuse (DRY).** Search existing code and tests before adding logic or components. Keep each business rule in one place. For example, have HTTP and MCP handlers call the same application operation. Share code when callers need the same behavior and the same changes. Keep independently evolving rules separate.
- **Design (SOLID, KISS, YAGNI).** Give each module a clear responsibility and keep dependencies explicit. Prefer the simplest design that meets current requirements. Introduce an abstraction when it protects a real boundary or simplifies existing code. Avoid speculative extension points.
- **Before committing.** Review the diff for duplication, maintainability, stale documentation and avoidable performance costs such as repeated queries or unnecessary rendering. Run the applicable formatting, analysis and test checks. Verify affected consumers when shared behavior changes.

## Database access

- Use EF Core LINQ, mapped relationships and EF writes. Do not add raw SQL to application code or migrations. Preserve the existing PostgreSQL isolation and locking guarantees in PostgresOperations and WorkspacePolicies until a verified provider equivalent exists. Keep privileged provisioning separate.
- Use the shared EF startup path for database creation, schema updates and installation data. Do not add setup queries, manual table creation, EnsureCreated or a second seeding path. Keep deployment permissions separate from application data.
- Generate migrations, designers and snapshots only with the pinned `dotnet ef migrations add` command for the affected context. Never write or patch them by hand. Correct the model and regenerate unapplied changes. Review generated scripts and run `dotnet ef migrations has-pending-model-changes` for both contexts.
- Define demo users, sample resumes and layout examples in typed C# under Persistence/Seeding. Keep owner samples opt-in and never overwrite live publications or reset accounts on startup.
- Preserve transaction boundaries, workspace isolation and consistent lock order across Identity, API and worker paths. Verify competing operations on independent PostgreSQL connections and isolation on reused connections.

## Pull request verification

- Target `main` by default. Check the remote base and diff before opening a PR. If stacking is explicitly requested, track the dependency and verify or retarget the open PR to `main` after its parent lands.
- Check the current head's required `CI Passed` result and Codex review summary, inline findings and unresolved threads separately. Report pending or unavailable results accurately. Address confirmed findings with regression coverage and repeat verification after fixes.
- Distinguish implemented, reviewed and merged work. Verify the resulting changes on remote `main` before reporting integration, including after squash merges. A merge into a feature branch alone does not establish integration.

## Review guidelines

- Prioritize reproducible correctness, security and privacy regressions. Cite the changed line, the affected caller and the smallest failing case.
- Flag new non-ASCII characters, including accented spellings of `resume`, section signs, smart punctuation and invisible BOMs. After staging changes, run `LC_ALL=C git grep --cached -IlP '[^\x00-\x7F]'` from the repository root. A clean scan lists no files and exits with status 1.
- Check API and MCP permission parity, including missing or expired credentials. Keep owner data out of recipient bundles, logs and test artifacts.
- Check migration rollback and explicit application against disposable PostgreSQL. Flag changes that silently migrate production data or weaken transaction and cancellation behavior.
- Check the affected Angular library and its consumers for keyboard access, safe text rendering, labels and shared rendering behavior.
- Flag changes that bypass locked installs, disable tests or analyzers, expose credentials to pull requests, or let a failed or skipped job satisfy `CI Passed`.
- Request focused regression coverage for uncovered behavior. Codex findings are advisory. This repository requires zero human approvals.

## Planning documents

Start with the [roadmap](docs/05-ROADMAP.md). Sections 1.4 and 2 specify the engineering and commit rules. The roadmap selects ASP.NET Core and Angular and supersedes the earlier stack proposal.

- [Product](docs/01-PRODUCT.md) defines user outcomes and acceptance criteria.
- [Architecture](docs/02-ARCHITECTURE.md) covers boundaries, data ownership and recovery. The supplied proposal is version 1.0. The roadmap cites 1.1, which is unavailable here.
- [Resume engine](docs/03-RESUME-ENGINE.md) covers field bindings, components, layout and rendering.
- [Integrations](docs/04-INTEGRATIONS.md) covers matching, MCP, sharing and analytics.

Verify the affected behavior and report the results in the pull request or handoff. Follow the roadmap's local commit rules. Pause after each planned pull request until the user asks to resume.
