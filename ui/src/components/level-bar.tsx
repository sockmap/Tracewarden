import { cn } from "@/lib/cn";
import { levelLabels } from "@/lib/labels";
import { levels, type Level } from "@/lib/types";
import { LevelIcon } from "./level-icon";

const fills: Record<Level, string> = {
  critical: "bg-critical",
  high: "bg-high",
  review: "bg-review",
  notice: "bg-notice",
  clear: "bg-clear",
};

interface LevelBarProps {
  counts: Record<Level, number>;
  selected: ReadonlySet<Level>;
  onToggle: (level: Level) => void;
}

export function LevelBar({ counts, selected, onToggle }: LevelBarProps) {
  const present = levels.filter((level) => counts[level] > 0);
  const summary = present.map((level) => `${levelLabels[level]} ${counts[level]}`).join(", ");
  return (
    <section aria-label="Entries by level" className="rounded-2xl border border-line bg-surface p-4 shadow-sm sm:p-5">
      <div role="img" aria-label={summary || "No entries"} className="flex h-2 gap-0.5 overflow-hidden rounded-full bg-sunken">
        {present.map((level) => (
          <span
            key={level}
            title={`${levelLabels[level]}: ${counts[level]}`}
            style={{ flexGrow: counts[level] }}
            className={cn("min-w-1.5 basis-0 transition-opacity", fills[level], selected.size > 0 && !selected.has(level) && "opacity-25")}
          />
        ))}
      </div>
      <div className="mt-4 grid grid-cols-2 gap-2 sm:grid-cols-5">
        {levels.map((level) => (
          <button
            key={level}
            type="button"
            aria-pressed={selected.has(level)}
            onClick={() => onToggle(level)}
            className="flex items-center gap-2.5 rounded-xl border border-transparent px-3 py-2 text-left transition-colors last:col-span-2 hover:bg-sunken aria-pressed:border-brand aria-pressed:bg-sunken sm:last:col-span-1"
          >
            <LevelIcon level={level} />
            <span>
              <span className="block text-xl leading-6 font-bold">{counts[level].toLocaleString("en-GB")}</span>
              <span className="block text-sm text-muted">{levelLabels[level]}</span>
            </span>
          </button>
        ))}
      </div>
    </section>
  );
}
