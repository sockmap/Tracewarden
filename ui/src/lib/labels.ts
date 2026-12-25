import type { Category, CoverageStatus, Entry, Level } from "./types";

export const levelLabels: Record<Level, string> = {
  critical: "Critical",
  high: "High",
  review: "Review",
  notice: "Notice",
  clear: "Clear",
};

export const categoryLabels: Record<Category, string> = {
  runKey: "Run keys",
  startupFolder: "Startup folders",
  service: "Services",
  driver: "Drivers",
  scheduledTask: "Scheduled tasks",
  winlogon: "Winlogon",
  imageHijack: "Image hijacks",
  wmiSubscription: "WMI events",
};

export const coverageLabels: Record<CoverageStatus, string> = {
  complete: "Read in full",
  partial: "Read in part",
  unavailable: "Not readable",
};

const signatureLabels: Record<string, string> = {
  trusted: "Signed",
  notSigned: "Not signed",
  hashMismatch: "Changed after signing",
  untrustedChain: "Signer not trusted",
  expired: "Signature expired",
  revoked: "Signature revoked",
  distrusted: "Signer blocked",
  error: "Signature check failed",
  notChecked: "Signature not checked",
};

const targetLabels: Record<string, string> = {
  present: "Found",
  missing: "File is missing",
  accessDenied: "No permission to read",
  networkPath: "On the network, not opened",
  cloudPlaceholder: "Stored in the cloud, not opened",
  unresolved: "File not identified",
  notApplicable: "No separate file",
  unreadable: "Could not be read",
};

const reasonLabels: Record<string, string> = {
  accessDenied: "No permission",
  notLoaded: "User not signed in",
  networkPath: "Network location",
  malformed: "Damaged data",
  failed: "Read failed",
  notVerifiable: "Cannot be confirmed",
};

export const signatureLabel = (status: string) => signatureLabels[status] ?? status;

export const targetLabel = (status: string) => targetLabels[status] ?? status;

export const reasonLabel = (reason: string) => reasonLabels[reason] ?? reason;

export function trustSummary({ target }: Entry): string {
  if (target.status !== "present") {
    return targetLabel(target.status);
  }

  const { status, publisher } = target.signature;
  return status === "trusted" && publisher ? publisher : signatureLabel(status);
}

export function formatTime(value: string): string {
  const time = new Date(value);
  return Number.isNaN(time.getTime())
    ? value
    : new Intl.DateTimeFormat("en-GB", { dateStyle: "medium", timeStyle: "short" }).format(time);
}

export function formatSize(bytes: number): string {
  if (bytes < 1024) {
    return `${bytes} B`;
  }

  const kilobytes = bytes / 1024;
  return kilobytes < 1024 ? `${kilobytes.toFixed(1)} KB` : `${(kilobytes / 1024).toFixed(1)} MB`;
}

export function plural(count: number, one: string, many = `${one}s`): string {
  return `${count.toLocaleString("en-GB")} ${count === 1 ? one : many}`;
}
