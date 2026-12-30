// The commands of the model tests (source/AnalyseTool.Extensions/Features/ModelTestCommands.cs,
// Testing/ModelTestResults.cs).
// The types come from the C# records: wire.g.ts is generated, see its first lines.

import type { CommandName, ModelTestCase, ModelTestInfo, ModelTestResult, ModelTestTemplate } from "./wire.g";

export type {
  AcceptModelTestFailuresRequest,
  CreateModelTestSuiteRequest,
  ModelTestTemplate,
  FixModelTestCasesRequest,
  ModelTestBaselineResult,
  ModelTestCase,
  ModelTestFixResult,
  ModelTestInfo,
  ModelTestList,
  ModelTestProgress,
  ModelTestResult,
  ModelTestRun,
  ModelTestStatistic,
  ModelTestStatisticsResult,
  ModelTestSuiteInfo,
  ModelTestTotals,
  ModelTestTrendPoint,
  RevitName,
  RunModelTestsRequest,
} from "./wire.g";

export const modelTestCommands = {
  GetModelTests: "GetModelTests",
  RunModelTests: "RunModelTests",
  GetModelTestResults: "GetModelTestResults",
  FixModelTestCases: "FixModelTestCases",
  AcceptModelTestFailures: "AcceptModelTestFailures",
  CreateModelTestSuite: "CreateModelTestSuite",
  GetModelTestStatistics: "GetModelTestStatistics",
  ResetModelTestStatistics: "ResetModelTestStatistics",
  SelectionInRevit: "SelectionInRevit",
  IsolationInRevit: "IsolationInRevit",
  ShowGeometry: "ShowGeometry",
  ShowElementsIn3D: "ShowElementsIn3D",
  ClearGeometry: "ClearGeometry",
} as const satisfies Record<string, CommandName>;

/** Sent to every page after a run, whoever started it. */
export const modelTestsRanEvent = "modelTestsRan";

/** Sent before every test of a run and once at its end, whoever started it (the pane, a window, an AI client). */
export const modelTestsProgressEvent = "modelTestsProgress";

/** Sent when the extensions were loaded again (a saved file): what Watch runs on. */
export const extensionsChangedEvent = "extensionsChanged";

export type TestKind = ModelTestInfo["kind"];
export type TestSeverity = ModelTestInfo["severity"];
export type TestStatus = ModelTestResult["status"];
export type CaseStatus = ModelTestCase["status"];

/** The templates of CreateModelTestSuite: the examples first. */
export const modelTestTemplates: { id: ModelTestTemplate; label: string; name: string; description: string }[] = [
  {
    id: "Examples",
    label: "Examples",
    name: "",
    description: "Three example tests to change: a rule on doors, a rule on rooms, a test of the whole model.",
  },
  {
    id: "ModelHealth",
    label: "Model health",
    name: "Model health",
    description:
      "Ready to run on any model: Revit warnings and duplicates, links and CAD, levels and grids pinned, rooms, sheets, views and their templates, tags of the open plan, in-place families, groups, duplicate types, what to purge, file size.",
  },
  {
    id: "Naming",
    label: "Naming",
    name: "Naming",
    description:
      "Names as a BIM standard wants them: no «Copy 1» or «(1)», no Generic types placed, sheet, view, room, family and material names. The masks of your office are skipped until you set them.",
  },
];

/** The folder of the tests AnalyseTool comes with (BundledModelTests on the host). */
export const bundledTestsId = "analysetool-tests";
