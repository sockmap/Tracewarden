import { CircleNotchIcon, FileArrowUpIcon, WarningIcon } from "@phosphor-icons/react";
import { useRef, useState, type DragEvent } from "react";
import { cn } from "@/lib/cn";
import { parseReport, ReportError } from "@/lib/report";
import type { Report } from "@/lib/types";
import { Button } from "./ui/button";

interface OpenReportProps {
  initialError: string | null;
  onOpen: (report: Report) => void;
}

export function OpenReport({ initialError, onOpen }: OpenReportProps) {
  const input = useRef<HTMLInputElement>(null);
  const [error, setError] = useState(initialError);
  const [loading, setLoading] = useState(false);
  const [hovering, setHovering] = useState(false);

  const open = async (file: File | undefined) => {
    if (!file) {
      return;
    }

    setError(null);
    setLoading(true);
    try {
      onOpen(parseReport(await file.text()));
    } catch (failure) {
      setError(failure instanceof ReportError ? failure.message : "The file could not be read.");
    } finally {
      setLoading(false);
    }
  };

  const drop = (event: DragEvent) => {
    event.preventDefault();
    setHovering(false);
    void open(event.dataTransfer.files[0]);
  };

  return (
    <main className="mx-auto -mt-4 max-w-3xl px-4 pb-16">
      <div
        onDragOver={(event) => {
          event.preventDefault();
          setHovering(true);
        }}
        onDragLeave={() => setHovering(false)}
        onDrop={drop}
        className={cn(
          "flex flex-col items-center rounded-2xl border-2 border-dashed border-line bg-surface px-6 py-14 text-center transition-colors",
          hovering && "border-brand bg-sunken",
        )}
      >
        <FileArrowUpIcon size={44} weight="duotone" aria-hidden className="text-brand" />
        <p className="mt-4 max-w-md text-muted">Drop a snapshot or comparison file here, or choose one. It stays in this browser tab.</p>
        <Button variant="solid" className="mt-5" disabled={loading} onClick={() => input.current?.click()}>
          {loading ? <CircleNotchIcon size={18} weight="duotone" className="animate-spin" /> : null}
          {loading ? "Reading file" : "Choose a JSON file"}
        </Button>
        <input
          ref={input}
          type="file"
          accept=".json,application/json"
          aria-label="Snapshot file"
          className="sr-only"
          tabIndex={-1}
          onChange={(event) => {
            void open(event.target.files?.[0]);
            event.target.value = "";
          }}
        />
      </div>
      {error ? (
        <p role="alert" className="mt-4 flex gap-2.5 rounded-xl border border-line bg-surface px-4 py-3 text-sm">
          <WarningIcon size={20} weight="duotone" aria-hidden className="shrink-0 text-critical" />
          {error}
        </p>
      ) : null}
    </main>
  );
}
