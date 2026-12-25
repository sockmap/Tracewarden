import { useState } from "react";
import { DiffView } from "@/components/diff-view";
import { Headline, Masthead } from "@/components/masthead";
import { OpenReport } from "@/components/open-report";
import { SnapshotView } from "@/components/snapshot-view";
import { headlineFor } from "@/lib/headline";
import type { Report } from "@/lib/types";
import { useTheme } from "@/lib/theme";

interface AppProps {
  initialReport: Report | null;
  initialError: string | null;
}

export function App({ initialReport, initialError }: AppProps) {
  const [theme, toggleTheme] = useTheme();
  const [report, setReport] = useState(initialReport);
  const headline = headlineFor(report);
  return (
    <>
      <Masthead theme={theme} onToggleTheme={toggleTheme}>
        <Headline {...headline} />
      </Masthead>
      {report === null ? <OpenReport initialError={initialError} onOpen={setReport} /> : null}
      {report?.kind === "snapshot" ? <SnapshotView snapshot={report.snapshot} /> : null}
      {report?.kind === "diff" ? <DiffView diff={report.diff} /> : null}
    </>
  );
}
