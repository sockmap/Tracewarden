import { LockKeyIcon, ShieldCheckIcon } from "@phosphor-icons/react";
import { categoryLabels, reasonLabel } from "@/lib/labels";
import type { Gap } from "@/lib/types";
import { EmptyState } from "./ui/empty-state";

export function GapList({ gaps, elevated }: { gaps: Gap[]; elevated: boolean }) {
  if (gaps.length === 0) {
    return <EmptyState icon={ShieldCheckIcon} title="Nothing was skipped" text="Every location that Tracewarden tried in these areas could be read." />;
  }

  return (
    <>
      {elevated ? null : (
        <p className="border-b border-line bg-sunken px-4 py-3 text-sm">
          This scan ran without administrator rights. A scan from an elevated terminal can read more of these places.
        </p>
      )}
      <ul>
        {gaps.map((gap) => (
          <li key={`${gap.category} ${gap.location} ${gap.detail}`} className="flex gap-3 border-b border-line px-4 py-3 last:border-b-0">
            <LockKeyIcon size={22} weight="duotone" aria-hidden className="shrink-0 text-brand" />
            <div className="min-w-0">
              <p className="font-semibold">
                {categoryLabels[gap.category]}: {reasonLabel(gap.reason).toLowerCase()}
              </p>
              <p className="font-mono text-xs leading-5 wrap-anywhere text-muted">{gap.location}</p>
              <p className="mt-0.5 text-sm">{gap.detail}</p>
            </div>
          </li>
        ))}
      </ul>
    </>
  );
}
