import {
  ArrowsLeftRightIcon,
  EqualsIcon,
  MinusCircleIcon,
  PlusCircleIcon,
  QuestionIcon,
  WarningIcon,
  type Icon,
} from "@phosphor-icons/react";
import { useState } from "react";
import type { Diff } from "@/lib/types";
import { EntryDetails, type OpenedEntry } from "./entry-details";
import { EntryRow } from "./entry-row";
import { EmptyState } from "./ui/empty-state";

interface Group {
  title: string;
  icon: Icon;
  items: OpenedEntry[];
}

export function DiffView({ diff }: { diff: Diff }) {
  const [opened, setOpened] = useState<OpenedEntry | null>(null);
  const groups = groupChanges(diff);
  const filled = groups.filter((group) => group.items.length > 0);
  return (
    <main className="mx-auto -mt-4 max-w-7xl px-4 pb-16 sm:px-8">
      <section aria-label="Changes by kind" className="rounded-2xl border border-line bg-surface p-4 shadow-sm">
        <dl className="grid grid-cols-2 gap-4 sm:grid-cols-5">
          {groups.map(({ title, icon: GroupIcon, items }) => (
            <div key={title} className="flex items-center gap-2.5">
              <GroupIcon size={24} weight="duotone" aria-hidden className="shrink-0 text-brand" />
              <div className="flex flex-col-reverse">
                <dt className="text-sm text-muted">{title}</dt>
                <dd className="text-xl leading-6 font-bold">{items.length}</dd>
              </div>
            </div>
          ))}
          <div className="flex items-center gap-2.5">
            <EqualsIcon size={24} weight="duotone" aria-hidden className="shrink-0 text-muted" />
            <div className="flex flex-col-reverse">
              <dt className="text-sm text-muted">Unchanged</dt>
              <dd className="text-xl leading-6 font-bold">{diff.unchangedCount.toLocaleString("en-GB")}</dd>
            </div>
          </div>
        </dl>
      </section>

      {diff.warnings.map((warning) => (
        <p key={warning} className="mt-4 flex gap-2.5 rounded-xl border border-line bg-surface px-4 py-3 text-sm">
          <WarningIcon size={20} weight="duotone" aria-hidden className="shrink-0 text-high" />
          {warning}
        </p>
      ))}

      {filled.length === 0 ? (
        <div className="mt-6 rounded-2xl border border-line bg-surface">
          <EmptyState icon={EqualsIcon} title="Nothing changed" text="Both snapshots contain the same entries with the same files." />
        </div>
      ) : null}

      {filled.map((group) => (
        <section key={group.title} className="mt-8">
          <h2 className="mb-2 text-lg font-bold">{group.title}</h2>
          <ul className="overflow-hidden rounded-2xl border border-line bg-surface shadow-sm">
            {group.items.map((item) => (
              <EntryRow key={item.entry.id} entry={item.entry} note={<RowNote item={item} />} onOpen={() => setOpened(item)} />
            ))}
          </ul>
        </section>
      ))}
      <EntryDetails opened={opened} onClose={() => setOpened(null)} />
    </main>
  );
}

function RowNote({ item }: { item: OpenedEntry }) {
  const text = item.changes
    ? `Changed: ${item.changes.map((change) => change.field).join(", ")}`
    : (item.note ?? item.entry.findings.map((finding) => finding.title).map((title) => `${title}.`).join(" "));
  return text ? <span className="mt-0.5 block text-sm">{text}</span> : null;
}

function groupChanges(diff: Diff): Group[] {
  return [
    { title: "Added", icon: PlusCircleIcon, items: diff.added.map((entry) => ({ entry })) },
    {
      title: "Changed",
      icon: ArrowsLeftRightIcon,
      items: diff.changed.map((change) => ({ entry: change.after, changes: change.fields })),
    },
    { title: "Removed", icon: MinusCircleIcon, items: diff.removed.map((entry) => ({ entry })) },
    { title: "Uncertain", icon: QuestionIcon, items: diff.uncertain.map(({ entry, reason }) => ({ entry, note: reason })) },
  ];
}
