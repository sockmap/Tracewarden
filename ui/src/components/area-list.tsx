import { categoryLabels, coverageLabels } from "@/lib/labels";
import type { Category, Coverage } from "@/lib/types";
import { CategoryIcon } from "./category-icon";

interface AreaListProps {
  coverage: Coverage[];
  selected: Category | null;
  onSelect: (category: Category | null) => void;
}

const itemClass =
  "flex w-full items-center gap-3 rounded-xl border border-line bg-surface px-3 py-2 text-left transition-colors hover:border-brand aria-pressed:border-brand aria-pressed:bg-sunken lg:border-transparent lg:bg-transparent lg:hover:border-transparent lg:hover:bg-sunken lg:aria-pressed:border-brand";

export function AreaList({ coverage, selected, onSelect }: AreaListProps) {
  const total = coverage.reduce((sum, area) => sum + area.entryCount, 0);
  return (
    <nav aria-label="Areas" className="grid grid-cols-2 content-start gap-2 lg:grid-cols-1 lg:gap-0.5">
      <button type="button" aria-pressed={selected === null} onClick={() => onSelect(null)} className={`${itemClass} col-span-2 lg:col-span-1`}>
        <span className="flex-1 font-semibold">All areas</span>
        <span className="text-sm tabular-nums text-muted">{total.toLocaleString("en-GB")}</span>
      </button>
      {coverage.map((area) => (
        <button
          key={area.category}
          type="button"
          aria-pressed={selected === area.category}
          onClick={() => onSelect(area.category)}
          className={itemClass}
        >
          <CategoryIcon category={area.category} />
          <span className="min-w-0 flex-1">
            <span className="block text-sm font-semibold">{categoryLabels[area.category]}</span>
            {area.status === "complete" ? null : (
              <span className="block truncate text-xs text-muted">{coverageLabels[area.status] ?? area.status}</span>
            )}
          </span>
          <span className="text-sm tabular-nums text-muted">{area.entryCount.toLocaleString("en-GB")}</span>
        </button>
      ))}
    </nav>
  );
}
