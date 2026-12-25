import { categories, levels, type Diff, type Report, type Snapshot } from "./types";

type Fields = Record<string, unknown>;

const supportedSchema = 1;

export class ReportError extends Error {}

export function readEmbeddedReport(page: Document): Report | null {
  const text = page.getElementById("tracewarden-data")?.textContent?.trim();
  return text ? parseReport(text) : null;
}

export function parseReport(text: string): Report {
  const value = parseJson(text);
  if (!isFields(value)) {
    throw new ReportError("This file is not a Tracewarden snapshot or comparison.");
  }

  if (value.kind === "snapshot") {
    return { kind: "snapshot", snapshot: toSnapshot(value.snapshot) };
  }

  if (value.kind === "diff") {
    return { kind: "diff", diff: toDiff(value.diff) };
  }

  return "schemaVersion" in value
    ? { kind: "snapshot", snapshot: toSnapshot(value) }
    : { kind: "diff", diff: toDiff(value) };
}

function parseJson(text: string): unknown {
  try {
    return JSON.parse(text);
  } catch {
    throw new ReportError("This file does not contain valid JSON.");
  }
}

function toSnapshot(value: unknown): Snapshot {
  if (isFields(value) && typeof value.schemaVersion === "number" && value.schemaVersion !== supportedSchema) {
    throw new ReportError(`This snapshot uses format ${value.schemaVersion}, but this report reads format ${supportedSchema}.`);
  }

  if (
    !isFields(value) ||
    typeof value.capturedAt !== "string" ||
    !isMachine(value.machine) ||
    !isListOf(value.entries, isEntry) ||
    !isListOf(value.gaps, isGap) ||
    !isListOf(value.coverage, isCoverage)
  ) {
    throw new ReportError("This snapshot is incomplete or damaged.");
  }

  return value as unknown as Snapshot;
}

function toDiff(value: unknown): Diff {
  if (
    !isFields(value) ||
    !isLabel(value.before) ||
    !isLabel(value.after) ||
    !isListOf(value.warnings, isText) ||
    !isListOf(value.added, isEntry) ||
    !isListOf(value.removed, isEntry) ||
    !isListOf(value.changed, isChange) ||
    !isListOf(value.uncertain, (item) => isFields(item) && isEntry(item.entry) && isText(item.reason)) ||
    typeof value.unchangedCount !== "number"
  ) {
    throw new ReportError("This file is not a complete Tracewarden snapshot or comparison.");
  }

  return value as unknown as Diff;
}

function isFields(value: unknown): value is Fields {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function isText(value: unknown): value is string {
  return typeof value === "string";
}

function isListOf(value: unknown, check: (item: unknown) => boolean): boolean {
  return Array.isArray(value) && value.every((item) => check(item));
}

function isMachine(value: unknown): boolean {
  return isFields(value) && isText(value.name) && isText(value.user) && isText(value.operatingSystem);
}

function isLabel(value: unknown): boolean {
  return isFields(value) && isText(value.capturedAt) && isMachine(value.machine) && typeof value.entryCount === "number";
}

function isCategory(value: unknown): boolean {
  return categories.some((category) => category === value);
}

function isGap(value: unknown): boolean {
  return isFields(value) && isCategory(value.category) && isText(value.location) && isText(value.detail) && isText(value.reason);
}

function isCoverage(value: unknown): boolean {
  return isFields(value) && isCategory(value.category) && isText(value.status) && typeof value.entryCount === "number";
}

function isFinding(value: unknown): boolean {
  return isFields(value) && isText(value.ruleId) && isText(value.title) && isText(value.reason) && typeof value.points === "number";
}

function isChange(value: unknown): boolean {
  return (
    isFields(value) &&
    isEntry(value.before) &&
    isEntry(value.after) &&
    isListOf(value.fields, (field) => isFields(field) && isText(field.field) && isText(field.before) && isText(field.after))
  );
}

function isEntry(value: unknown): boolean {
  return (
    isFields(value) &&
    [value.id, value.name, value.location, value.command, value.state, value.principal, value.trigger].every(isText) &&
    isCategory(value.category) &&
    levels.some((level) => level === value.level) &&
    typeof value.score === "number" &&
    isFields(value.target) &&
    isText(value.target.status) &&
    isFields(value.target.signature) &&
    isText(value.target.signature.status) &&
    isListOf(value.findings, isFinding) &&
    isFields(value.details) &&
    Object.values(value.details).every(isText)
  );
}
