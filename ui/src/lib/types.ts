export const levels = ["critical", "high", "review", "notice", "clear"] as const;
export const categories = [
  "runKey",
  "startupFolder",
  "service",
  "driver",
  "scheduledTask",
  "winlogon",
  "imageHijack",
  "wmiSubscription",
] as const;

export type Level = (typeof levels)[number];
export type Category = (typeof categories)[number];
export type CoverageStatus = "complete" | "partial" | "unavailable";

export interface Finding {
  ruleId: string;
  title: string;
  points: number;
  reason: string;
}

export interface Signature {
  status: string;
  publisher: string | null;
  source: string | null;
  detail: string | null;
}

export interface Target {
  status: string;
  path: string | null;
  sha256: string | null;
  size: number | null;
  modifiedAt: string | null;
  signature: Signature;
  note: string | null;
}

export interface Entry {
  id: string;
  category: Category;
  name: string;
  location: string;
  command: string;
  state: "enabled" | "disabled" | "unknown";
  principal: string;
  trigger: string;
  hostProgram: string | null;
  decodedCommand: string | null;
  target: Target;
  score: number;
  level: Level;
  findings: Finding[];
  details: Record<string, string>;
}

export interface Machine {
  name: string;
  user: string;
  operatingSystem: string;
  elevated: boolean;
}

export interface Coverage {
  category: Category;
  status: CoverageStatus;
  entryCount: number;
  gapCount: number;
}

export interface Gap {
  category: Category;
  location: string;
  reason: string;
  detail: string;
}

export interface Snapshot {
  schemaVersion: number;
  toolVersion: string;
  capturedAt: string;
  machine: Machine;
  coverage: Coverage[];
  gaps: Gap[];
  entries: Entry[];
}

export interface SnapshotLabel {
  capturedAt: string;
  machine: Machine;
  entryCount: number;
  gapCount: number;
}

export interface FieldChange {
  field: string;
  before: string;
  after: string;
}

export interface Diff {
  before: SnapshotLabel;
  after: SnapshotLabel;
  warnings: string[];
  added: Entry[];
  removed: Entry[];
  changed: { before: Entry; after: Entry; fields: FieldChange[] }[];
  uncertain: { entry: Entry; direction: "added" | "removed"; reason: string }[];
  unchangedCount: number;
}

export type Report = { kind: "snapshot"; snapshot: Snapshot } | { kind: "diff"; diff: Diff };
