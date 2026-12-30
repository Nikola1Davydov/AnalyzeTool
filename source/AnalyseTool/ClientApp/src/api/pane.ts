// The commands of the dock pane (source/AnalyseTool/Features/Pane/PaneCommands.cs).
// The types come from the C# records: wire.g.ts is generated, see its first lines.

import type { CommandName } from "./wire.g";

export type {
  ButtonRunResult,
  PaneButton,
  PaneFolder,
  PaneOverview,
  PaneProfileResult,
} from "./wire.g";

export const paneCommands = {
  GetPaneButtons: "GetPaneButtons",
  RunButton: "RunButton",
  RefreshButtons: "RefreshButtons",
  /** Turning an extension on or off: the command of the extensions, named here for the pane. */
  SetFolderEnabled: "SetExtensionEnabled",
  GetPaneProfile: "GetPaneProfile",
  SavePaneProfile: "SavePaneProfile",
} as const satisfies Record<string, CommandName>;
