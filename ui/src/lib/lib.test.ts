import { readFileSync } from "node:fs";
import { emptyFilter, countLevels, filterEntries, toggleLevel } from "./filter";
import { headlineFor } from "./headline";
import { formatSize, trustSummary } from "./labels";
import { parseReport, readEmbeddedReport, ReportError } from "./report";
import type { Snapshot } from "./types";

const incidentText = readFileSync("../samples/incident.json", "utf8");

function incident(): Snapshot {
  const report = parseReport(incidentText);
  if (report.kind !== "snapshot") {
    throw new Error("expected a snapshot");
  }

  return report.snapshot;
}

describe("parseReport", () => {
  it("reads a plain snapshot and an embedded one", () => {
    const embedded = parseReport(JSON.stringify({ kind: "snapshot", snapshot: JSON.parse(incidentText) }));
    expect(embedded).toEqual(parseReport(incidentText));
  });

  it("reads a comparison", () => {
    const { capturedAt, machine, entries } = incident();
    const label = { capturedAt, machine, entryCount: 1, gapCount: 0 };
    const diff = { before: label, after: label, warnings: [], added: [entries[0]], removed: [], changed: [], uncertain: [], unchangedCount: 2 };
    expect(parseReport(JSON.stringify(diff)).kind).toBe("diff");
    expect(() => parseReport(JSON.stringify({ ...diff, added: [{}] }))).toThrow(ReportError);
  });

  it.each(["", "{", "[]", "null", "3", "{}", '{"kind":"snapshot"}', '{"kind":"diff"}', '{"schemaVersion":1}'])("rejects %j", (text) => {
    expect(() => parseReport(text)).toThrow(ReportError);
  });

  it("names an unsupported format", () => {
    expect(() => parseReport(incidentText.replace('"schemaVersion": 1', '"schemaVersion": 9'))).toThrow(/format 9/);
  });

  it.each([
    ['"level": "critical"', '"level": "constructor"'],
    ['"category": "runKey"', '"category": "toString"'],
    ['"findings": [', '"findings": [null,'],
    ['"principal": "robin"', '"principal": {}'],
  ])("rejects a snapshot with %s replaced", (from, to) => {
    expect(incidentText).toContain(from);
    expect(() => parseReport(incidentText.replace(from, to))).toThrow(ReportError);
  });

  it("treats an empty data slot as no report", () => {
    document.body.innerHTML = '<script id="tracewarden-data" type="application/json"></script>';
    expect(readEmbeddedReport(document)).toBeNull();
  });
});

describe("filterEntries", () => {
  const { entries } = incident();

  it("keeps everything without filters", () => {
    expect(filterEntries(entries, emptyFilter)).toHaveLength(entries.length);
  });

  it("combines area, level and words", () => {
    const found = filterEntries(entries, { text: "TEMP svchost", category: "runKey", levels: new Set(["critical"]) });
    expect(found.map((entry) => entry.name)).toEqual(["Windows Host"]);
  });

  it("finds rules and hashes", () => {
    const hash = entries[0]?.target.sha256 ?? "";
    expect(filterEntries(entries, { ...emptyFilter, text: "tw404" })).toHaveLength(1);
    expect(filterEntries(entries, { ...emptyFilter, text: hash }).length).toBeGreaterThan(0);
  });

  it("counts every entry once", () => {
    const total = Object.values(countLevels(entries)).reduce((sum, count) => sum + count, 0);
    expect(total).toBe(entries.length);
  });

  it("clears the level filter when every level is selected", () => {
    const four = new Set(["critical", "high", "review", "notice"] as const);
    expect(toggleLevel(four, "clear").size).toBe(0);
    expect([...toggleLevel(new Set(["high"]), "high")]).toEqual([]);
  });
});

describe("texts", () => {
  it("counts critical and high entries in the headline", () => {
    expect(headlineFor({ kind: "snapshot", snapshot: incident() }).title).toBe("8 entries on ORCHARD-07 need a closer look");
    expect(headlineFor({ kind: "snapshot", snapshot: { ...incident(), entries: [] } }).title).toContain("No high-risk entries");
  });

  it("shows the publisher only for trusted files", () => {
    const { entries } = incident();
    const altered = entries.find((entry) => entry.target.signature.status === "hashMismatch");
    const trusted = entries.find((entry) => entry.name === "FernhillBackup");
    expect(altered && trustSummary(altered)).toBe("Changed after signing");
    expect(trusted && trustSummary(trusted)).toBe("Fernhill Systems GmbH");
  });

  it("formats sizes", () => {
    expect([formatSize(0), formatSize(1536), formatSize(5 * 1024 * 1024)]).toEqual(["0 B", "1.5 KB", "5.0 MB"]);
  });
});
