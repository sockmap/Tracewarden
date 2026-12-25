import { cleanup, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { readFileSync } from "node:fs";
import { App } from "./app";
import { parseReport } from "./lib/report";
import type { Diff, Report, Snapshot } from "./lib/types";

const text = readFileSync("../samples/incident.json", "utf8");
const report = parseReport(text) as Extract<Report, { kind: "snapshot" }>;

function show(initialReport: Report | null, initialError: string | null = null) {
  return render(<App initialReport={initialReport} initialError={initialError} />);
}

function withSnapshot(change: Partial<Snapshot>): Report {
  return { kind: "snapshot", snapshot: { ...report.snapshot, ...change } };
}

beforeEach(() => {
  window.matchMedia = (query) => ({ matches: false, media: query }) as MediaQueryList;
});

afterEach(cleanup);

describe("snapshot", () => {
  it("opens an entry and explains its score", async () => {
    show(report);
    await userEvent.click(screen.getByRole("button", { name: /Windows Host/ }));
    const dialog = within(screen.getByRole("dialog", { name: "Windows Host" }));
    expect(dialog.getByText("System program name outside the Windows folder")).toBeTruthy();
    expect(dialog.getByText("+50")).toBeTruthy();
    await userEvent.keyboard("{Escape}");
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("filters by area, level and text, then resets", async () => {
    show(report);
    await userEvent.click(within(screen.getByRole("navigation", { name: "Areas" })).getByRole("button", { name: /Services/ }));
    expect(screen.getAllByRole("listitem").filter((item) => item.querySelector("button"))).toHaveLength(3);
    await userEvent.type(screen.getByRole("searchbox"), "nothing like this");
    expect(screen.getByText("No matching entries")).toBeTruthy();
    await userEvent.click(screen.getByRole("button", { name: "Clear filters" }));
    expect(screen.getByRole("button", { name: /Windows Host/ })).toBeTruthy();
  });

  it("lists what was not read", async () => {
    show(report);
    await userEvent.click(screen.getByRole("tab", { name: /Not read/ }));
    expect(screen.getByText(/ran without administrator rights/)).toBeTruthy();
    expect(screen.getAllByText("HKU\\S-1-5-19").length).toBeGreaterThan(0);
  });

  it("states when nothing was skipped", async () => {
    show(withSnapshot({ gaps: [] }));
    await userEvent.click(screen.getByRole("tab", { name: /Not read/ }));
    expect(screen.getByText("Nothing was skipped")).toBeTruthy();
  });

  it("shows long lists in steps", async () => {
    const [first] = report.snapshot.entries;
    const entries = Array.from({ length: 250 }, (_, index) => ({ ...first, id: `${index}`, name: `Entry ${index}` }));
    show(withSnapshot({ entries: entries as Snapshot["entries"] }));
    expect(screen.queryByText("Entry 100")).toBeNull();
    await userEvent.click(screen.getByRole("button", { name: "Show 100 more of 150" }));
    await userEvent.click(screen.getByRole("button", { name: "Show 50 more of 50" }));
    expect(screen.getByText("Entry 249")).toBeTruthy();
  });

  it("renders hostile names as text", () => {
    const [first] = report.snapshot.entries;
    const { container } = show(withSnapshot({ entries: [{ ...first, name: "<img src=x onerror=alert(1)>" }] as Snapshot["entries"] }));
    expect(container.querySelector("img[src=x]")).toBeNull();
    expect(screen.getByText("<img src=x onerror=alert(1)>")).toBeTruthy();
  });
});

describe("comparison", () => {
  const { capturedAt, machine, entries } = report.snapshot;
  const label = { capturedAt, machine, entryCount: 1, gapCount: 0 };
  const [first, second, third] = entries as [Snapshot["entries"][0], Snapshot["entries"][0], Snapshot["entries"][0]];
  const diff: Diff = {
    before: label,
    after: label,
    warnings: ["Only one snapshot is elevated."],
    added: [first],
    removed: [],
    changed: [{ before: second, after: second, fields: [{ field: "SHA-256", before: "aaa", after: "bbb" }] }],
    uncertain: [{ entry: third, direction: "removed", reason: "It may still exist." }],
    unchangedCount: 4,
  };

  it("groups changes and shows both values", async () => {
    show({ kind: "diff", diff });
    expect(screen.getByRole("heading", { name: `3 differences on ${machine.name}` })).toBeTruthy();
    expect(screen.getByText("Only one snapshot is elevated.")).toBeTruthy();
    expect(screen.getByText("It may still exist.")).toBeTruthy();
    await userEvent.click(screen.getByRole("button", { name: /Changed: SHA-256/ }));
    expect(screen.getByText("aaa")).toBeTruthy();
    expect(screen.getByText("bbb")).toBeTruthy();
  });

  it("states when nothing changed", () => {
    show({ kind: "diff", diff: { ...diff, warnings: [], added: [], changed: [], uncertain: [] } });
    expect(screen.getByText("Nothing changed")).toBeTruthy();
  });
});

describe("without a report", () => {
  it("opens a snapshot file", async () => {
    show(null);
    await userEvent.upload(screen.getByLabelText("Snapshot file"), new File([text], "a.json", { type: "application/json" }));
    expect(await screen.findByRole("button", { name: /Windows Host/ })).toBeTruthy();
  });

  it("explains a file it cannot use", async () => {
    show(null);
    await userEvent.upload(screen.getByLabelText("Snapshot file"), new File(["{"], "a.json", { type: "application/json" }));
    expect((await screen.findByRole("alert")).textContent).toContain("valid JSON");
  });

  it("shows an error from the embedded data", () => {
    show(null, "This snapshot is incomplete or damaged.");
    expect(screen.getByRole("alert").textContent).toContain("damaged");
  });
});
