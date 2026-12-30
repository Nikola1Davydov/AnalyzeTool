import type { ModelTestInfo, ModelTestResult, TestSeverity } from "../../api/modelTests";

// The severity its author gave a test decides how loud its failure is: Error is red, Warning orange, Info only informs.
// A test that threw is a bug in the test: it stays red whatever its severity.

export type SeverityTone = "error" | "warning" | "info";

/** The colour a failure of this severity shows in. */
export function toneOf(severity: TestSeverity): SeverityTone {
  return severity === "Info" ? "info" : severity === "Warning" ? "warning" : "error";
}

/** What the author asks for with a severity, in words. */
export const severityText: Record<TestSeverity, string> = {
  Error: "Error — must be fixed",
  Warning: "Warning — should be fixed",
  Info: "Info — worth knowing",
};

export type NewBySeverity = Record<TestSeverity, number>;

/** The new failures of the tests, by severity. */
export function newBySeverity(tests: ModelTestInfo[], resultOf: (id: string) => ModelTestResult | undefined): NewBySeverity {
  const counts: NewBySeverity = { Error: 0, Warning: 0, Info: 0 };
  for (const test of tests) counts[test.severity] += resultOf(test.id)?.new ?? 0;
  return counts;
}

/** `3 new failures · 1 warning · 2 info`; empty when nothing new failed. */
export function describeNew(counts: NewBySeverity): string {
  const parts = [];
  if (counts.Error) parts.push(`${counts.Error} new failure${counts.Error === 1 ? "" : "s"}`);
  if (counts.Warning) parts.push(`${counts.Warning} new warning${counts.Warning === 1 ? "" : "s"}`);
  if (counts.Info) parts.push(`${counts.Info} new info`);
  return parts.join(" · ");
}

function rank(test: ModelTestInfo, result: ModelTestResult | undefined): number {
  switch (result?.status) {
    case "failed":
      // An Error first, then a test that threw, a Warning, an Info
      return test.severity === "Error" ? 0 : test.severity === "Warning" ? 2 : 3;
    case "error":
      return 1;
    case "inconclusive":
      return 4;
    default:
      return 5;
  }
}

/** The tests with the worst failures first; the others keep the order they are declared in. */
export function worstFirst(tests: ModelTestInfo[], resultOf: (id: string) => ModelTestResult | undefined): ModelTestInfo[] {
  return [...tests].sort((left, right) => rank(left, resultOf(left.id)) - rank(right, resultOf(right.id)));
}
