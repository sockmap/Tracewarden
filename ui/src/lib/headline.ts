import { countLevels } from "./filter";
import { formatTime, plural } from "./labels";
import type { Diff, Report, Snapshot } from "./types";

export interface HeadlineText {
  title: string;
  facts: string[];
}

export function headlineFor(report: Report | null): HeadlineText {
  if (report === null) {
    return { title: "Know what starts before you do", facts: ["No report is loaded"] };
  }

  return report.kind === "snapshot" ? snapshotHeadline(report.snapshot) : diffHeadline(report.diff);
}

function snapshotHeadline({ entries, machine, capturedAt, gaps }: Snapshot): HeadlineText {
  const counts = countLevels(entries);
  const urgent = counts.critical + counts.high;
  const title =
    urgent > 0
      ? `${plural(urgent, "entry", "entries")} on ${machine.name} ${urgent === 1 ? "needs" : "need"} a closer look`
      : `No high-risk entries found on ${machine.name}`;
  return {
    title,
    facts: [
      formatTime(capturedAt),
      machine.operatingSystem,
      `Scanned as ${machine.user}, ${machine.elevated ? "with" : "without"} administrator rights`,
      gaps.length === 0 ? "Everything was read" : `${plural(gaps.length, "place")} not read`,
    ],
  };
}

function diffHeadline({ before, after, added, changed, removed, uncertain }: Diff): HeadlineText {
  const total = added.length + changed.length + removed.length + uncertain.length;
  return {
    title: total === 0 ? `Nothing changed on ${after.machine.name}` : `${plural(total, "difference")} on ${after.machine.name}`,
    facts: [`From ${formatTime(before.capturedAt)}`, `To ${formatTime(after.capturedAt)}`],
  };
}
