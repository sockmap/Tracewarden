import {
  BroadcastIcon,
  CalendarDotsIcon,
  CpuIcon,
  FolderOpenIcon,
  GearSixIcon,
  KeyIcon,
  SignInIcon,
  SwapIcon,
  type Icon,
} from "@phosphor-icons/react";
import type { Category } from "@/lib/types";

const icons: Record<Category, Icon> = {
  runKey: KeyIcon,
  startupFolder: FolderOpenIcon,
  service: GearSixIcon,
  driver: CpuIcon,
  scheduledTask: CalendarDotsIcon,
  winlogon: SignInIcon,
  imageHijack: SwapIcon,
  wmiSubscription: BroadcastIcon,
};

export function CategoryIcon({ category, size = 20 }: { category: Category; size?: number }) {
  const CategoryGlyph = icons[category];
  return <CategoryGlyph size={size} weight="duotone" aria-hidden className="shrink-0 text-brand" />;
}
