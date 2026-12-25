import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { App } from "./app";
import "./index.css";
import { readEmbeddedReport, ReportError } from "./lib/report";
import type { Report } from "./lib/types";

function loadReport(): { report: Report | null; error: string | null } {
  try {
    return { report: readEmbeddedReport(document), error: null };
  } catch (failure) {
    return { report: null, error: failure instanceof ReportError ? failure.message : "The report data could not be read." };
  }
}

const root = document.getElementById("root");
if (root) {
  const { report, error } = loadReport();
  createRoot(root).render(
    <StrictMode>
      <App initialReport={report} initialError={error} />
    </StrictMode>,
  );
}
