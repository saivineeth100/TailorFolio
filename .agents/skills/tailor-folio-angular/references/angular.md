# Angular rules

## Create and change code

- Inspect the workspace, installed local CLI, package manager, lockfile, compatibility and generator defaults. Select the latest mutually compatible stable Angular, CLI, Node.js, TypeScript and dependency versions. Use supported migration paths. Keep CI reproducible with pinned tools and locked installs.
- Use Angular CLI for workspace creation and all application, library, component, service, directive, pipe and guard scaffolding. For npm, run `npx ng generate component <feature/name> --project <actual-project> --dry-run` from the workspace. Verify the paths. Repeat without the dry run. Implement in the generated files. Keep the spec. Never manually create a component, even for a primitive, dialog, fixture or test host.
- Use `ng add` for install schematics and `ng update` for Angular migrations through the workspace CLI. Use package-manager commands for other dependencies and removals. Never hand-edit dependency sections, project configuration or lockfiles to install or update a package. Record generator and package commands.
- Group by feature inside the owning project. Put reusable controls, theme support and resume blocks in separate reusable library projects with public exports. Keep session and API services in their own core boundary. Avoid app-to-library cycles and deep imports. Keep owner-only services out of recipient bundles.

## Implement components

- Prefer standalone components, typed inputs and outputs, dependency injection and small templates. Keep rendering pure. Use computed signals for derived state, deliberate change detection and stable item or placement IDs for list tracking. Avoid effects for propagating state that can be derived.
- Use typed reactive forms for complex profile editing. Keep incomplete input recoverable. Indicate edit scope, save state and errors. Preserve focus, selection and unsaved content across conflicts. Distinguish reset from hide, and preview from approval.
- Use semantic HTML, accessible names, keyboard interaction, visible focus, helpful validation, touch targets and alternatives to dragging. Test narrow layouts, zoom, empty content, long text and mixed scripts.
- Resolve style through typed tokens, scoped theme providers and declared overrides. Keep the editor's theme independent of the resume. Test color contrast, font fallback, responsive reading order and pagination. Use the same approved components and typed data for owner preview, recipient web and PDF.
- For user-created resume blocks, save versioned declarative compositions of allowed primitives. Never compile applicant code or execute uploaded templates. Fetch authorized catalog metadata from the shared API. Preserve immutable component versions, slot types, permissions and theme inheritance. An applicant saving a block requires no Angular generation. Coordinate API and MCP discovery when the contract changes.

## Verify

Build libraries and their consumers in dependency order. Run the affected project test targets in non-watch mode and verify test counts. Exercise keyboard behavior, theme inheritance, rendered output and data isolation. For catalog changes compare allowed editor and MCP results, revoked grants and existing pinned versions. Record CLI evidence and update the Markdown guide when a path or responsibility changes.
