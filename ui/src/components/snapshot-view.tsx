import * as Tabs from "@radix-ui/react-tabs";
import { MagnifyingGlassIcon } from "@phosphor-icons/react";
import { useMemo, useState } from "react";
import { countLevels, emptyFilter, filterEntries, toggleLevel, type EntryFilter } from "@/lib/filter";
import type { Entry, Snapshot } from "@/lib/types";
import { AreaList } from "./area-list";
import { EntryDetails } from "./entry-details";
import { EntryList } from "./entry-list";
import { GapList } from "./gap-list";
import { LevelBar } from "./level-bar";

const tabClass =
  "-mb-px border-b-2 border-transparent px-1 py-3 text-sm font-semibold text-muted hover:text-ink data-[state=active]:border-brand data-[state=active]:text-ink";

export function SnapshotView({ snapshot }: { snapshot: Snapshot }) {
  const [filter, setFilter] = useState<EntryFilter>(emptyFilter);
  const [opened, setOpened] = useState<Entry | null>(null);
  const inArea = useMemo(
    () => filterEntries(snapshot.entries, { ...emptyFilter, category: filter.category }),
    [snapshot.entries, filter.category],
  );
  const entries = useMemo(() => filterEntries(inArea, filter), [inArea, filter]);
  const gaps = snapshot.gaps.filter((gap) => filter.category === null || gap.category === filter.category);
  const listKey = `${filter.text}|${filter.category}|${[...filter.levels].join()}`;

  return (
    <main className="mx-auto -mt-4 max-w-7xl px-4 pb-16 sm:px-8">
      <LevelBar
        counts={countLevels(inArea)}
        selected={filter.levels}
        onToggle={(level) => setFilter({ ...filter, levels: toggleLevel(filter.levels, level) })}
      />
      <div className="mt-6 grid gap-6 lg:grid-cols-[15rem_minmax(0,1fr)]">
        <AreaList coverage={snapshot.coverage} selected={filter.category} onSelect={(category) => setFilter({ ...filter, category })} />
        <Tabs.Root defaultValue="entries" className="min-w-0 self-start overflow-hidden rounded-2xl border border-line bg-surface shadow-sm">
          <div className="flex flex-wrap items-center gap-x-5 border-b border-line px-4">
            <Tabs.List aria-label="Scan results" className="flex gap-5">
              <Tabs.Trigger value="entries" className={tabClass}>
                Entries <span className="ml-1 font-normal tabular-nums">{entries.length.toLocaleString("en-GB")}</span>
              </Tabs.Trigger>
              <Tabs.Trigger value="gaps" className={tabClass}>
                Not read <span className="ml-1 font-normal tabular-nums">{gaps.length.toLocaleString("en-GB")}</span>
              </Tabs.Trigger>
            </Tabs.List>
            <SearchField text={filter.text} onChange={(text) => setFilter({ ...filter, text })} />
          </div>
          <Tabs.Content value="entries">
            <EntryList key={listKey} entries={entries} onOpen={setOpened} onReset={() => setFilter(emptyFilter)} />
          </Tabs.Content>
          <Tabs.Content value="gaps">
            <GapList gaps={gaps} elevated={snapshot.machine.elevated} />
          </Tabs.Content>
        </Tabs.Root>
      </div>
      <EntryDetails opened={opened ? { entry: opened } : null} onClose={() => setOpened(null)} />
    </main>
  );
}

function SearchField({ text, onChange }: { text: string; onChange: (text: string) => void }) {
  return (
    <label className="relative my-2 w-full sm:ml-auto sm:w-72">
      <span className="sr-only">Search entries</span>
      <MagnifyingGlassIcon size={18} weight="duotone" aria-hidden className="absolute top-1/2 left-3 -translate-y-1/2 text-muted" />
      <input
        type="search"
        value={text}
        onChange={(event) => onChange(event.target.value)}
        placeholder="Name, path, hash or publisher"
        className="h-10 w-full rounded-lg border border-line bg-canvas pr-3 pl-9 text-sm placeholder:text-muted"
      />
    </label>
  );
}
