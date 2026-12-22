# `frontend/projects/ui-kit/`

Provides accessible text fields and action buttons for Angular consumers.

- [`package.json`](../../../../../../frontend/projects/ui-kit/package.json) - Declares the `ui-kit` package, Angular peer dependencies and public entry point for library consumers.
- `src/`
  - `lib/`
    - `controls/`
      - `text-field/`
        - [`text-field.ts`](../../../../../../frontend/projects/ui-kit/src/lib/controls/text-field/text-field.ts) - Defines native input settings and optional field help.
        - [`text-field.html`](../../../../../../frontend/projects/ui-kit/src/lib/controls/text-field/text-field.html) - Associates a required control with a visible label and description.
        - [`text-field.scss`](../../../../../../frontend/projects/ui-kit/src/lib/controls/text-field/text-field.scss) - Sizes native inputs and formats help.
        - [`text-field.spec.ts`](../../../../../../frontend/projects/ui-kit/src/lib/controls/text-field/text-field.spec.ts) - Checks input type, label association and help.
      - `action/`
        - [`action.html`](../../../../../../frontend/projects/ui-kit/src/lib/controls/action/action.html) - Projects the label into a native non-submit button, binds the disabled state and emits clicks.
        - [`action.scss`](../../../../../../frontend/projects/ui-kit/src/lib/controls/action/action.scss) - Styles the button's minimum height, color, hover, disabled and keyboard focus states.
        - [`action.spec.ts`](../../../../../../frontend/projects/ui-kit/src/lib/controls/action/action.spec.ts) - Checks that the button cannot submit a form and fires once when enabled and never while disabled.
        - [`action.ts`](../../../../../../frontend/projects/ui-kit/src/lib/controls/action/action.ts) - Defines `tf-action`, its disabled input and its `activated` output for host components.
  - [`public-api.ts`](../../../../../../frontend/projects/ui-kit/src/public-api.ts) - Exports `TextField` and `Action` through the public `ui-kit` import.
- [`tsconfig.lib.json`](../../../../../../frontend/projects/ui-kit/tsconfig.lib.json) - Enables declaration output for `ui-kit` and excludes its specs from the library build.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/ui-kit/tsconfig.spec.json) - Includes `ui-kit` test sources and Vitest globals in a separate compilation.
