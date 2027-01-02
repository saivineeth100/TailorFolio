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
| Admin | `admin@example.test` | `Demo@123456` | Manage members, edit drafts and the profile, approve and rename revisions, restore copies, and manage links. Set an approved Studio revision as the public homepage. |
| Editor | `editor@example.test` | `Demo@123456` | Create drafts, change content and designs, save the first layout, restore copies and manage sharing. Approval requires a reviewer or admin. |
| Reviewer | `reviewer@example.test` | `Demo@123456` | Inspect drafts, review saved layouts, approve and rename revisions, and print. No content editing or link management. |
| Viewer | `viewer@example.test` | `Demo@123456` | Open drafts and saved revisions and print them. Cannot edit, approve or share. |

The original `demo@user.com` / `Demo@123456` login retains its old workspace and can also access TailorFolio Studio as an editor. Public logins cannot use password recovery or site-wide administration. The four example roles are fixed in the studio. Try changing roles in a new workspace.

1. Sign in as the editor. If the studio is empty, choose **Add sample resumes**. Open a draft, save a design or choose **Review and sharing** then **Review saved draft** to save its default layout.
2. Sign in as the reviewer. Open the same draft, choose **Review saved draft**, give the revision a name and approve it.
3. Choose **Saved resumes** to open or print any approved version. Editors and admins can use **Restore as copy** to start a new draft without changing the original.
4. In **Saved resumes**, choose **Manage sharing** beside a revision to create a link or manage existing links. Use **Shared only** to find revisions with a web link, including expired or withdrawn links. Copy or open a link from its row. Choose **More** for the hosted PDF, delivery settings or link withdrawal. **View engagement report** opens a separate page. **Back to sharing** returns to the same links. Choose **Back to review** for the resume preview.
5. Choose **Workspaces** to create another space. Workspace admins can rename the space and use **Members** to add a confirmed account by email, edit its role or remove it. Members can read the entire workspace. Owners can delete eligible workspaces by typing the current name. Deletion withdraws shared links and hides the workspace from all members.

### Publish, export and measure a saved resume

- **Homepage**. Sign in as the demo admin and open **TailorFolio Studio > Saved resumes > Open revision > Public homepage**. Choose **Set as default resume** and confirm the revision. Anyone with the demo login can replace this public page. Use fictional details only.
- **Clean PDF**. Under **Manage sharing**, choose **Prepare clean PDF** and then **Download clean PDF**. The document keeps direct links without measurement.
- **Tracking**. For a new link, expand **Measurement and destinations** and select the activity to measure. The public demo measures selected activity automatically and lets visitors opt out. To track links in a PDF, select **Links in hosted and downloaded PDFs**, create the link and choose **More > Prepare hosted PDF**. Tracked links need internet access and stop working when the share expires or is withdrawn. A saved file opening on a computer cannot be counted reliably. Existing shares keep their original settings.

### Manage roles and permissions

- **Workspace**. Open **Roles & permissions** in a workspace you administer. Choose **New role**, give it a name and select Edit, Approve or Share in any combination. Assign it under **Members**. For example, a writer with only Edit can change drafts and designs and cannot issue links or approve revisions.
- **Resume**. Under **Roles & permissions > Resume access**, assign a different role to one member and one draft. The role replaces the three permissions for that draft and its revisions. Removing the assignment restores the workspace role. Changing the member's workspace role clears their overrides. Membership still gives read access to the full workspace, including its profile.
- **Site**. A private site admin can open [Users & roles](https://tailorfolio.saivineeth.com/admin/users/) and choose **Roles & permissions**. Define a role with **View users**, **Manage users** or **View history**. Assign it to an existing verified User under **Assignments**. Managing users requires directory access and only covers ordinary User access. Only site admins can grant Admin or configure site roles. Public demo accounts cannot receive site roles beyond User.
- **History**. Each permissions screen shows the last 100 access changes for that scope. Editing a custom role updates everyone using it. Remove all assignments before deleting a role. Built-in roles stay fixed.

### MCP access

A signed-in user can grant an MCP client access within a workspace. Use the workspace ID from the workspace URL and the [MCP consent and token instructions](docs/DEVELOPMENT.md). The token must identify the member, workspace, client and live grant. For example, an editor with the required draft, field, evidence and `drafts.arrange` permissions can use `edit_resume` to reorder allowed items or change their components. Membership alone grants no MCP tool access. The server checks the current role and the specific grant on every call. A downgrade to Viewer removes editing from discovery and blocks calls with the old token, unless another draft still grants the action. A resume role never adds resources or fields to the MCP grant.

## Open Design Studio

Open a draft to start in Design Studio. Choose **Layouts** (**Layout** on phones) and select a layout to update the canvas immediately. Use **Undo** to go back, or **Save design** to keep it. Choose **Print preview** to check the pages. On phones, open **Live view** first.

In an empty workspace, choose **Add sample resumes** to save two drafts and a sample master profile. Open either draft to try Design Studio. Reviewers and admins can approve either sample. The samples and your edits remain available after a reload.

In **Design**, choose **Components** to build a reusable block. Save the component, apply it to a record and save the design. Open **Review and sharing** to see the saved layout immediately. Opening the dialog leaves unsaved edits and published revisions unchanged. A reviewer or admin can give the revision a name and approve it before an editor creates a link. Withdrawing a link stops future access through that link.

## For developers

See the [developer guide](docs/DEVELOPMENT.md) for local setup, testing, deployment and project documentation.
