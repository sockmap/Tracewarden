import { CheckIcon, CopyIcon } from "@phosphor-icons/react";
import { useState, type ReactNode } from "react";
import { categoryLabels, formatSize, formatTime, levelLabels, signatureLabel, targetLabel } from "@/lib/labels";
import type { Entry, FieldChange, Finding } from "@/lib/types";
import { LevelIcon } from "./level-icon";
import { Sheet } from "./ui/sheet";

export interface OpenedEntry {
  entry: Entry;
  changes?: FieldChange[];
  note?: string;
}

interface EntryDetailsProps {
  opened: OpenedEntry | null;
  onClose: () => void;
}

export function EntryDetails({ opened, onClose }: EntryDetailsProps) {
  if (!opened) {
    return null;
  }

  const { entry, changes, note } = opened;
  return (
    <Sheet open title={entry.name} description={`${categoryLabels[entry.category]}, ${entry.location}`} onClose={onClose}>
      {note ? <p className="rounded-xl bg-sunken px-4 py-3 text-sm">{note}</p> : null}
      {changes ? <Changes changes={changes} /> : null}
      <Score entry={entry} />
      <Command label="Command" text={entry.command} />
      {entry.decodedCommand ? <Command label="Decoded command" text={entry.decodedCommand} /> : null}
      <TargetFacts entry={entry} />
      <LaunchFacts entry={entry} />
    </Sheet>
  );
}

function Changes({ changes }: { changes: FieldChange[] }) {
  return (
    <Section title="What changed">
      <ul className="space-y-3">
        {changes.map((change) => (
          <li key={change.field}>
            <p className="text-sm font-semibold">{change.field}</p>
            <dl className="mt-1 grid grid-cols-[3.75rem_minmax(0,1fr)] gap-y-1 font-mono text-xs leading-5">
              <dt className="font-sans text-muted">Before</dt>
              <dd className="wrap-anywhere text-muted">{change.before}</dd>
              <dt className="font-sans text-muted">After</dt>
              <dd className="wrap-anywhere">{change.after}</dd>
            </dl>
          </li>
        ))}
      </ul>
    </Section>
  );
}

function Score({ entry }: { entry: Entry }) {
  return (
    <Section title="Why it has this score">
      <p className="flex items-center gap-2">
        <LevelIcon level={entry.level} size={26} />
        <span className="text-2xl font-bold">{entry.score}</span>
        <span className="text-muted">of 100, {levelLabels[entry.level].toLowerCase()}</span>
      </p>
      {entry.findings.length === 0 ? (
        <p className="mt-2 text-sm text-muted">No rule matched. This does not prove that the program is safe.</p>
      ) : (
        <ul className="mt-3 divide-y divide-line border-y border-line">
          {entry.findings.map((finding) => (
            <FindingRow key={finding.ruleId} finding={finding} />
          ))}
        </ul>
      )}
    </Section>
  );
}

function FindingRow({ finding }: { finding: Finding }) {
  return (
    <li className="grid grid-cols-[2.75rem_minmax(0,1fr)] gap-x-2 py-3">
      <span className="font-bold tabular-nums">+{finding.points}</span>
      <div>
        <p className="font-semibold">
          {finding.title} <span className="font-mono text-xs font-normal text-muted">{finding.ruleId}</span>
        </p>
        <p className="mt-0.5 text-sm wrap-anywhere text-muted">{finding.reason}</p>
      </div>
    </li>
  );
}

function Command({ label, text }: { label: string; text: string }) {
  return (
    <Section title={label} action={<CopyButton text={text} label={label} />}>
      <p className="rounded-xl bg-sunken px-4 py-3 font-mono text-sm leading-6 wrap-anywhere whitespace-pre-wrap">{text}</p>
    </Section>
  );
}

function CopyButton({ text, label }: { text: string; label: string }) {
  const [state, setState] = useState<"idle" | "copied" | "failed">("idle");
  const copy = async () => {
    try {
      await navigator.clipboard.writeText(text);
      setState("copied");
    } catch {
      setState("failed");
    }
  };
  const CopyGlyph = state === "copied" ? CheckIcon : CopyIcon;
  return (
    <button
      type="button"
      onClick={() => void copy()}
      onBlur={() => setState("idle")}
      aria-label={`Copy ${label.toLowerCase()}`}
      className="inline-flex h-8 items-center gap-1.5 rounded-lg px-2 text-sm text-muted hover:bg-sunken hover:text-ink"
    >
      <CopyGlyph size={16} weight="duotone" />
      <span aria-live="polite">{{ idle: "Copy", copied: "Copied", failed: "Copy failed" }[state]}</span>
    </button>
  );
}

function TargetFacts({ entry }: { entry: Entry }) {
  const { target } = entry;
  const { signature } = target;
  const source = signature.source === "Catalog" ? " (Windows catalog)" : "";
  return (
    <Section title="Target file">
      <Facts
        facts={[
          ["Status", targetLabel(target.status)],
          ["Path", target.path, true],
          ["Started by", entry.hostProgram, true],
          ["Signature", target.status === "present" ? signatureLabel(signature.status) + source : null],
          ["Publisher", signature.publisher],
          ["Signature detail", signature.detail],
          ["SHA-256", target.sha256, true],
          ["Size", target.size === null ? null : formatSize(target.size)],
          ["Modified", target.modifiedAt ? formatTime(target.modifiedAt) : null],
          ["Note", target.note],
        ]}
      />
    </Section>
  );
}

function LaunchFacts({ entry }: { entry: Entry }) {
  const states = { enabled: "On", disabled: "Off", unknown: "Unknown" };
  return (
    <Section title="How it starts">
      <Facts
        facts={[
          ["State", states[entry.state]],
          ["When", entry.trigger],
          ["Runs as", entry.principal],
          ...Object.entries(entry.details).map(([name, value]): Fact => [name, value]),
        ]}
      />
    </Section>
  );
}

type Fact = [name: string, value: string | null, code?: boolean];

function Facts({ facts }: { facts: Fact[] }) {
  return (
    <dl className="space-y-2 text-sm">
      {facts
        .filter(([, value]) => value !== null)
        .map(([name, value, code]) => (
          <div key={name} className="grid gap-x-4 sm:grid-cols-[9rem_minmax(0,1fr)]">
            <dt className="text-muted">{name}</dt>
            <dd className={code ? "font-mono text-xs leading-5 wrap-anywhere" : "wrap-anywhere"}>{value}</dd>
          </div>
        ))}
    </dl>
  );
}

function Section({ title, action, children }: { title: string; action?: ReactNode; children: ReactNode }) {
  return (
    <section>
      <div className="mb-2 flex min-h-8 items-center justify-between gap-3">
        <h2 className="font-bold">{title}</h2>
        {action}
      </div>
      {children}
    </section>
  );
}
