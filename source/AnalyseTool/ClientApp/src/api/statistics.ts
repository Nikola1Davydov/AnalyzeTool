// The commands of the button statistics (source/AnalyseTool/Features/Statistics/ButtonStatistics.cs).
// The types come from the C# records: wire.g.ts is generated, see its first lines.

import type { CommandName } from "./wire.g";

export type {
  ButtonStatistic,
  ButtonStatisticsResult,
  ResetButtonStatisticsRequest,
  ResetButtonStatisticsResult,
} from "./wire.g";

export const statisticsCommands = {
  GetButtonStatistics: "GetButtonStatistics",
  ResetButtonStatistics: "ResetButtonStatistics",
} as const satisfies Record<string, CommandName>;
