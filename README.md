# TailorFolio

TailorFolio is a resume editor in development. You can [view Sai Vineeth Tallapudi's public resume](https://tailorfolio.saivineeth.com/) without an account.

## Explore the public resume

The resume covers Sai's work at Accounting Companion, his open-source .NET SDK TallyConnector and his background in audit and taxation. Open it on a phone or desktop to see how the layout adapts. Phones start in **Reading view** so you can read at full text size. **Page view** restores the paper layout. Choose **Print resume** to print the document without the site controls. **My resumes** opens the private workspace.

## Sign in to the editor

Site operators can [seed a private administrator and editor](deploy/README.md#seed-private-accounts). Each has a separate workspace and a password chosen during setup.

Open the [hosted resume editor](https://tailorfolio.saivineeth.com/admin/editor/) and sign in with the shared demo account.

| Email | Password |
|---|---|
| `demo@user.com` | `Demo@123456` |

Anyone can use this account. Use fictional information for your own edits. Everyone who signs in shares the same saved workspace. The account cannot publish the homepage or manage users or roles. Site administrators can [select a default resume](deploy/README.md#publish-the-homepage-resume) from their approved revisions. Email recovery is disabled for this shared login.

## Open Design Studio

In **My resumes**, open a draft, then choose **Design** in the resume toolbar. If you have unsaved wording changes, select **Save this resume** first.

In an empty workspace, choose **Add sample resumes** to save two private drafts and a master profile based on the public resume. Open either sample to try Design Studio. The samples and your edits remain available after a reload.

In **Design**, choose **Components** to build a reusable block. Save the component, apply it to a record and save the design. Use **Preview** to check the print layout. In **Review and sharing**, review the saved draft and approve a revision before creating a link. Withdrawing a link stops future access through that link.

## For developers

See the [developer guide](docs/DEVELOPMENT.md) for local setup, testing, deployment and project documentation.
