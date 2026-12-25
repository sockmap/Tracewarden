import { MagnifyingGlassIcon } from "@phosphor-icons/react";
import { useState } from "react";
import type { Entry } from "@/lib/types";
import { EntryRow } from "./entry-row";
import { Button } from "./ui/button";
import { EmptyState } from "./ui/empty-state";

const pageSize = 100;

interface EntryListProps {
  entries: Entry[];
  onOpen: (entry: Entry) => void;
  onReset: () => void;
}

export function EntryList({ entries, onOpen, onReset }: EntryListProps) {
  const [visible, setVisible] = useState(pageSize);
  if (entries.length === 0) {
    return (
      <EmptyState
        icon={MagnifyingGlassIcon}
        title="No matching entries"
        text="No entry fits the current search and filters."
        action={<Button onClick={onReset}>Clear filters</Button>}
      />
    );
  }

  const remaining = entries.length - visible;
  return (
    <>
      <ul>
        {entries.slice(0, visible).map((entry) => (
          <EntryRow key={entry.id} entry={entry} onOpen={() => onOpen(entry)} />
        ))}
      </ul>
      {remaining > 0 ? (
        <div className="border-t border-line p-4 text-center">
          <Button onClick={() => setVisible(visible + pageSize)}>
            Show {Math.min(pageSize, remaining)} more of {remaining.toLocaleString("en-GB")}
          </Button>
        </div>
      ) : null}
    </>
  );
}
