import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { mkdirSync, mkdtempSync, readdirSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { pathToFileURL } from "node:url";
import { chromium } from "playwright-core";

const repository = resolve(import.meta.dirname, "../..");
const program = join(repository, "src/Tracewarden.Cli/bin/Release/net8.0-windows/tracewarden.exe");
const images = process.argv[2] ? resolve(process.argv[2]) : null;
const work = mkdtempSync(join(tmpdir(), "tracewarden-e2e-"));
const problems = [];

function createReport(prefix, ...command) {
  execFileSync(program, [...command, "--output", work]);
  return pathToFileURL(join(work, readdirSync(work).find((name) => name.startsWith(prefix) && name.endsWith(".html")))).href;
}

async function openPage(browser, url, options) {
  const page = await browser.newPage(options);
  page.on("console", (message) => ["error", "warning"].includes(message.type()) && problems.push(message.text()));
  page.on("pageerror", (error) => problems.push(error.message));
  page.on("request", (request) => /^(file|data|blob):/.test(request.url()) || problems.push(`Request to ${request.url()}`));
  await page.goto(url);
  await page.evaluate(() => document.fonts.ready);
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
  assert.ok(overflow <= 0, `${url} is ${overflow}px too wide at ${page.viewportSize().width}px`);
  return page;
}

async function capture(page, name) {
  if (images) {
    mkdirSync(images, { recursive: true });
    await page.waitForTimeout(300);
    await page.screenshot({ path: join(images, `${name}.png`) });
  }
}

async function checkSnapshot(browser, url) {
  const page = await openPage(browser, url, { viewport: { width: 1360, height: 900 }, colorScheme: "light" });
  assert.equal(await page.getByRole("heading", { level: 1 }).textContent(), "8 entries on ORCHARD-07 need a closer look");
  await capture(page, "report-desktop");

  await page.getByRole("button", { name: /Windows Host/ }).focus();
  await page.keyboard.press("Enter");
  await page.getByRole("dialog", { name: "Windows Host" }).waitFor();
  await capture(page, "entry-details");
  await page.keyboard.press("Escape");
  await page.getByRole("dialog").waitFor({ state: "detached" });
  assert.match(await page.evaluate(() => document.activeElement.textContent), /Windows Host/);

  await page.getByRole("button", { name: /^\D*\d+\s*Critical$/ }).click();
  await page.getByRole("searchbox").fill("sethc");
  assert.equal(await page.getByRole("tabpanel").getByRole("listitem").count(), 1);
  await page.getByRole("searchbox").fill("no such entry");
  await page.getByText("No matching entries").waitFor();
  await page.getByRole("button", { name: "Clear filters" }).click();

  await page.getByRole("tab", { name: /Not read/ }).click();
  await page.getByText(/without administrator rights\. A scan/).waitFor();
  await page.getByRole("button", { name: "Use dark colours" }).click();
  await page.getByRole("tab", { name: /Entries/ }).click();
  await capture(page, "report-dark");
  await page.close();
}

async function checkMobile(browser, snapshotUrl, diffUrl) {
  const options = { viewport: { width: 390, height: 844 }, colorScheme: "light", reducedMotion: "reduce" };
  const page = await openPage(browser, snapshotUrl, options);
  await capture(page, "report-mobile");
  await page.getByRole("button", { name: /Telemetry Refresh/ }).click();
  await page.getByText("Decoded command").waitFor();
  const dialog = page.getByRole("dialog");
  assert.ok((await dialog.boundingBox()).width <= 390);
  assert.ok(await dialog.evaluate((element) => element.scrollWidth <= element.clientWidth));
  await capture(page, "entry-mobile");
  await page.close();

  const comparison = await openPage(browser, diffUrl, options);
  await capture(comparison, "comparison-mobile");
  await comparison.close();
}

async function checkDiff(browser, url) {
  const page = await openPage(browser, url, { viewport: { width: 1360, height: 900 }, colorScheme: "light" });
  assert.equal(await page.getByRole("heading", { level: 1 }).textContent(), "10 differences on ORCHARD-07");
  await capture(page, "comparison-desktop");
  await page.getByRole("button", { name: /Changed: SHA-256/ }).first().click();
  await page.getByText("What changed").waitFor();
  await page.close();
}

async function checkViewer(browser) {
  const url = pathToFileURL(join(repository, "ui/dist/index.html")).href;
  const page = await openPage(browser, url, { viewport: { width: 1360, height: 900 }, colorScheme: "light" });
  await page.getByLabel("Snapshot file").setInputFiles(join(repository, "ui/package.json"));
  await page.getByRole("alert").waitFor();
  await capture(page, "viewer");
  await page.getByLabel("Snapshot file").setInputFiles(join(repository, "samples/baseline.json"));
  await page.getByRole("heading", { name: "No high-risk entries found on ORCHARD-07" }).waitFor();
  await page.close();
}

const browser = await chromium.launch({ channel: "msedge", headless: true });
try {
  const snapshotUrl = createReport("report-", "report", join(repository, "samples/incident.json"));
  const diffUrl = createReport("diff-", "diff", join(repository, "samples/baseline.json"), join(repository, "samples/incident.json"));
  await checkSnapshot(browser, snapshotUrl);
  await checkMobile(browser, snapshotUrl, diffUrl);
  await checkDiff(browser, diffUrl);
  await checkViewer(browser);
  assert.deepEqual(problems, []);
  process.stdout.write("All report checks passed in Microsoft Edge\n");
} finally {
  await browser.close();
  rmSync(work, { recursive: true, force: true });
}
