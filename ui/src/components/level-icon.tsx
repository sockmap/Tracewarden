import { CheckCircleIcon, EyeIcon, InfoIcon, SirenIcon, WarningIcon, type Icon } from "@phosphor-icons/react";
import { cn } from "@/lib/cn";
import type { Level } from "@/lib/types";

const icons: Record<Level, Icon> = {
  critical: SirenIcon,
  high: WarningIcon,
  review: EyeIcon,
  notice: InfoIcon,
  clear: CheckCircleIcon,
};

const colors: Record<Level, string> = {
  critical: "text-critical",
  high: "text-high",
  review: "text-review",
  notice: "text-notice",
  clear: "text-muted",
};

export function LevelIcon({ level, size = 22, className }: { level: Level; size?: number; className?: string }) {
  const LevelGlyph = icons[level];
  return <LevelGlyph size={size} weight="duotone" aria-hidden className={cn("shrink-0", colors[level], className)} />;
}
