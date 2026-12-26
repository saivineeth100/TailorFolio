import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import packagedChromium from '@sparticuz/chromium';
import { chromium } from 'playwright-core';

export const browserVersion = '158.0.8127.0';

/** The caller supplies a fresh private home and extraction directory for this process. */
export async function launchPrintBrowser() {
  assert.ok(process.env.TMPDIR && process.env.TMPDIR === process.env.HOME);
  assert.equal(process.platform, 'linux');
  assert.equal(process.arch, 'x64');
  const browser = await chromium.launch({
    executablePath: await packagedChromium.executablePath(),
  });
  try {
    assert.equal(browser.version(), browserVersion);
    return browser;
  } catch (error) {
    await browser.close();
    throw error;
  }
}

export function inspectPdf(pdf, command, args) {
  return execFileSync(command, args, { input: pdf, encoding: 'utf8', timeout: 10000 });
}
