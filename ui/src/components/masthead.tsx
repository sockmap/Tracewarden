import { MoonIcon, SunIcon } from "@phosphor-icons/react";
import { Fragment, type ReactNode } from "react";
import mark from "@/mark.svg";
import type { Theme } from "@/lib/theme";

interface MastheadProps {
  theme: Theme;
  onToggleTheme: () => void;
  children?: ReactNode;
}

export function Masthead({ theme, onToggleTheme, children }: MastheadProps) {
  const ThemeIcon = theme === "dark" ? SunIcon : MoonIcon;
  return (
    <header className="bg-pine text-[#e6efeb]">
      <div className="mx-auto max-w-7xl px-4 pt-4 pb-8 sm:px-8">
        <div className="flex items-center gap-3">
          <img src={mark} alt="" className="size-9 rounded-lg ring-1 ring-white/15" />
          <span className="text-lg font-bold tracking-tight">Tracewarden</span>
          <button
            type="button"
            onClick={onToggleTheme}
            aria-label={theme === "dark" ? "Use light colours" : "Use dark colours"}
            className="ml-auto grid size-10 place-items-center rounded-lg text-lime hover:bg-white/10 focus-visible:outline-lime"
          >
            <ThemeIcon size={20} weight="duotone" />
          </button>
        </div>
        {children}
      </div>
    </header>
  );
}

export function Headline({ title, facts }: { title: string; facts: string[] }) {
  return (
    <div className="mt-8">
      <h1 className="max-w-3xl text-3xl leading-tight font-bold tracking-tight text-balance sm:text-[2.6rem]">
        {title.split(" ").map((word, index) => (
          <Fragment key={index}>
            {index > 0 ? " " : null}
            <span className="whitespace-nowrap">{word}</span>
          </Fragment>
        ))}
      </h1>
      <ul className="mt-3 flex flex-wrap gap-x-5 gap-y-1 text-sm text-[#b4c7bf]">
        {facts.map((fact) => (
          <li key={fact}>{fact}</li>
        ))}
      </ul>
    </div>
  );
}
