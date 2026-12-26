import assert from 'node:assert/strict';
import { launchPrintBrowser } from './print-runtime.mjs';

export { browserVersion, inspectPdf } from './print-runtime.mjs';

export function launchFixtureBrowser(stage) {
  // The package reuses TMPDIR/chromium if present. Require the isolated runner directory.
  assert.ok(
    process.env.TMPDIR && process.env.TMPDIR === process.env.HOME,
    'Run scripts/verify.sh ' + stage,
  );
  return launchPrintBrowser();
}
