# TailorFolio

TailorFolio is a resume editor in development. You can [visit the public homepage](https://tailorfolio.saivineeth.com/) without an account.

## Explore the public resume

The homepage shows the approved revision an administrator selected as the default. A new installation starts with no published resume. Once published, the resume uses the saved design. The homepage opens in **Reading view** at every screen size. Choose **Print resume** in the header to print the saved paper layout without site controls. **My resumes** opens your workspace.

## Sign in to the editor

Site operators can [seed a private administrator and editor](deploy/README.md#seed-private-accounts). Each has a separate workspace and a password chosen during setup.

Open the [resume editor](https://tailorfolio.saivineeth.com/admin/editor/) and choose **Workspaces** to switch between personal and shared projects. Each workspace has its own master profile, drafts, saved revisions and sharing links. A user can have different roles in different workspaces.

### Try the public demo

These four public logins share **TailorFolio Studio**. Use fictional information only. Anyone using the same login can see its work, including any other workspace you give it access to.

| Workspace role | Email | Password | What you can do in TailorFolio Studio |
|---|---|---|---|
| Admin | `admin@example.test` | `Demo@123456` | Manage members, edit drafts and the profile, approve and rename revisions, restore copies, and manage links. On demo installations with homepage publishing enabled, set an approved revision as the default. |
| Editor | `editor@example.test` | `Demo@123456` | Create drafts, change content and designs, save the first layout, restore copies and manage sharing. Approval requires a reviewer or admin. |
| Reviewer | `reviewer@example.test` | `Demo@123456` | Inspect drafts, review saved layouts, approve and rename revisions, and print. No content editing or link management. |
| Viewer | `viewer@example.test` | `Demo@123456` | Open drafts and saved revisions and print them. Cannot edit, approve or share. |

The original `demo@user.com` / `Demo@123456` login retains its old workspace and can also access TailorFolio Studio as an editor. Public logins cannot use password recovery or site-wide administration. The four example roles are fixed in the studio. Try changing roles in a new workspace.

1. Sign in as the editor. If the studio is empty, choose **Add sample resumes**. Open a draft, save a design or choose **Review and sharing** then **Review saved draft** to save its default layout.
2. Sign in as the reviewer. Open the same draft, choose **Review saved draft**, give the revision a name and approve it.
3. Choose **Saved resumes** to open or print any approved version. Editors and admins can use **Restore as copy** to start a new draft without changing the original.
4. As an editor or admin, open a saved revision and create a web link. Use **Sharing** to open the revision and copy or withdraw its links. **View engagement report** opens a separate page. **Back to sharing** returns to the revision.
5. Choose **Workspaces** to create another space. Workspace admins can rename the space and use **Members** to add a confirmed account by email, edit its role or remove it. Members can read the entire workspace. Owners can delete eligible workspaces by typing the current name. Deletion withdraws shared links and hides the workspace from all members.

### MCP access

A signed-in user can grant an MCP client access within a workspace. Use the workspace ID from the workspace URL and the [MCP consent and token instructions](docs/DEVELOPMENT.md). The token must identify the member, workspace, client and live grant. For example, an editor with the required draft, field, evidence and `drafts.arrange` permissions can use `edit_resume` to reorder allowed items or change their components. Membership alone grants no MCP tool access. The server checks the current role and the specific grant on every call. A downgrade to Viewer removes editing from discovery and blocks calls with the old token.

## Open Design Studio

Open a draft to start in Design Studio. Choose **Layouts** (**Layout** on phones) and select a layout to update the canvas immediately. Use **Undo** to go back, or **Save design** to keep it. Choose **Print preview** to check the pages. On phones, open **Live view** first.

In an empty workspace, choose **Add sample resumes** to save two drafts and a sample master profile. Open either draft to try Design Studio. Reviewers and admins can approve either sample. The samples and your edits remain available after a reload.

In **Design**, choose **Components** to build a reusable block. Save the component, apply it to a record and save the design. Open the **Review and sharing** dialog and choose **Review saved draft**. A reviewer or admin can give the revision a name and approve it before an editor creates a link. Withdrawing a link stops future access through that link.

## For developers

See the [developer guide](docs/DEVELOPMENT.md) for local setup, testing, deployment and project documentation.
