// The add-in's own commands: versions, MCP, and the window/Explorer helpers the pages need.
// The types come from the C# records: wire.g.ts is generated, see its first lines.

import { bridge } from "revit-bridge";
import type { BrowseFileRequest, BrowseFolderRequest, BrowseResult, CommandName, McpInfo } from "./wire.g";

export type {
  AppInfo,
  BrowseFileRequest,
  BrowseFolderRequest,
  BrowseResult,
  McpInfo,
  RevitTheme,
  SetMcpEnabledRequest,
  UpdateInfo,
} from "./wire.g";

export const appCommands = {
  GetAppInfo: "GetAppInfo",
  SetMcpEnabled: "SetMcpEnabled",
  SetScriptingEnabled: "SetScriptingEnabled",
  SetAiPagesEnabled: "SetAiPagesEnabled",
  GetUpdate: "GetUpdate",
  OpenPath: "OpenPath",
  BrowseFolder: "BrowseFolder",
  BrowseFile: "BrowseFile",
  OpenWindow: "OpenWindow",
  OpenUrl: "OpenUrl",
  GetRevitTheme: "GetRevitTheme",
} as const satisfies Record<string, CommandName>;

export type McpState = McpInfo["state"];

/** Opens a folder in Explorer, or a file with its program. */
export function openPath(path: string) {
  return bridge.invoke<null>(appCommands.OpenPath, { path });
}

/** Opens another AnalyseTool window on a route, e.g. `/extensions`. */
export function openWindow(route: string) {
  return bridge.invoke<null>(appCommands.OpenWindow, { route });
}

/** The folder picker; `null` when the user cancelled. */
export async function browseFolder(request: BrowseFolderRequest = {}) {
  return (await bridge.invoke<BrowseResult>(appCommands.BrowseFolder, request)).path;
}

/** The open/save file dialog; `null` when the user cancelled. */
export async function browseFile(request: BrowseFileRequest = {}) {
  return (await bridge.invoke<BrowseResult>(appCommands.BrowseFile, request)).path;
}

/** A path inside a folder, with the folder's separator. */
export function joinPath(folder: string, relative: string) {
  const separator = folder.includes("\\") ? "\\" : "/";
  const tail = relative.replace(/[\\/]/g, separator);
  return folder.endsWith(separator) ? folder + tail : folder + separator + tail;
}
