// The commands of the model tests (source/AnalyseTool.Extensions/Features/ModelTestCommands.cs,
// Testing/ModelTestResults.cs).
// The types come from the C# records: wire.g.ts is generated, see its first lines.

import type { CommandName, ModelTestCase, ModelTestInfo, ModelTestResult } from "./wire.g";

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
