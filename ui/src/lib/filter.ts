import { levels, type Category, type Entry, type Level } from "./types";

export interface EntryFilter {
  text: string;
  category: Category | null;
  levels: ReadonlySet<Level>;
}

export const emptyFilter: EntryFilter = { text: "", category: null, levels: new Set() };

export function filterEntries(entries: readonly Entry[], filter: EntryFilter): Entry[] {
  const words = filter.text.toLowerCase().split(/\s+/).filter(Boolean);
  return entries.filter(
    (entry) =>
      (filter.category === null || entry.category === filter.category) &&
      (filter.levels.size === 0 || filter.levels.has(entry.level)) &&
      (words.length === 0 || matchesWords(entry, words)),
  );
}

export function countLevels(entries: readonly Entry[]): Record<Level, number> {
  const counts: Record<Level, number> = { critical: 0, high: 0, review: 0, notice: 0, clear: 0 };
  for (const entry of entries) {
    counts[entry.level] += 1;
  }

  return counts;
}

export function toggleLevel(selected: ReadonlySet<Level>, level: Level): ReadonlySet<Level> {
  const next = new Set(selected);
  if (!next.delete(level)) {
    next.add(level);
  }

  return next.size === levels.length ? new Set() : next;
}

function matchesWords(entry: Entry, words: string[]): boolean {
  const text = [
    entry.name,
    entry.command,
    entry.location,
    entry.principal,
    entry.target.path,
    entry.target.sha256,
    entry.target.signature.publisher,
    ...entry.findings.flatMap((finding) => [finding.ruleId, finding.title]),
  ]
    .join("\n")
    .toLowerCase();
  return words.every((word) => text.includes(word));
}
