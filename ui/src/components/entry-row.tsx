import type { ReactNode } from "react";
import { categoryLabels, levelLabels, trustSummary } from "@/lib/labels";
import type { Entry } from "@/lib/types";
import { LevelIcon } from "./level-icon";

interface EntryRowProps {
  entry: Entry;
  note?: ReactNode;
  onOpen: () => void;
}

export function EntryRow({ entry, note, onOpen }: EntryRowProps) {
  return (
    <li className="border-b border-line last:border-b-0">
      <button
        type="button"
        onClick={onOpen}
        className="grid w-full grid-cols-[auto_minmax(0,1fr)] items-start gap-x-3 gap-y-1 px-4 py-3 text-left transition-colors hover:bg-sunken focus-visible:-outline-offset-2 md:grid-cols-[auto_minmax(0,1fr)_11rem]"
      >
        <span className="flex w-14 items-center gap-1.5">
          <LevelIcon level={entry.level} />
          <span className="sr-only">{levelLabels[entry.level]}, score</span>
          <span className="text-sm font-bold tabular-nums">{entry.score}</span>
        </span>
        <span className="min-w-0">
          <span className="flex min-w-0 items-baseline gap-2">
            <span className="truncate font-semibold">{entry.name}</span>
            {entry.state === "disabled" ? <span className="shrink-0 text-xs text-muted">Off</span> : null}
          </span>
          <span className="block truncate font-mono text-xs leading-5 text-muted">{entry.target.path ?? entry.command}</span>
          {note ?? (entry.findings.length > 0 ? <span className="mt-0.5 block text-sm">{entry.findings.map((finding) => finding.title).join(". ")}.</span> : null)}
        </span>
        <span className="col-start-2 min-w-0 text-sm md:col-start-3 md:text-right">
          <span className="mr-2 text-muted md:mr-0 md:block md:truncate">{categoryLabels[entry.category]}</span>
          <span className="text-muted md:block md:truncate">{trustSummary(entry)}</span>
        </span>
      </button>
    </li>
  );
}
