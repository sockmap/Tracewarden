import type { ComponentProps } from "react";
import { cn } from "@/lib/cn";

const variants = {
  solid: "bg-brand text-canvas hover:opacity-90",
  outline: "border border-line bg-surface text-ink hover:border-brand",
  ghost: "text-muted hover:bg-sunken hover:text-ink",
};

interface ButtonProps extends ComponentProps<"button"> {
  variant?: keyof typeof variants;
}

export function Button({ variant = "outline", className, type = "button", ...props }: ButtonProps) {
  return (
    <button
      type={type}
      className={cn(
        "inline-flex h-10 shrink-0 items-center justify-center gap-2 rounded-lg px-3.5 text-sm font-semibold transition-colors",
        variants[variant],
        className,
      )}
      {...props}
    />
  );
}
