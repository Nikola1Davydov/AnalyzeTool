import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect } from "react";
import { modelTestCommands, modelTestsRanEvent, type ModelTestRun } from "../../api/modelTests";
import { bridge } from "revit-bridge";
import { useActiveDocument } from "../../revit/hooks";

/**
 * The latest results of the tests on the active document, null before the first run. Kept fresh: a run from an AI client or
 * another window comes in too, and another document brings its own.
 */
export function useLatestRun() {
  const queryClient = useQueryClient();
  const document = useActiveDocument();
  useEffect(() => bridge.on(modelTestsRanEvent, () => void queryClient.invalidateQueries({ queryKey: ["modelTestResults"] })), [queryClient]);
  return useQuery({
    queryKey: ["modelTestResults", document.data?.key ?? null],
    enabled: document.isSuccess,
    queryFn: ({ signal }) => bridge.invoke<ModelTestRun | null>(modelTestCommands.GetModelTestResults, null, { signal }),
  });
}
