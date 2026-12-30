// The extension commands (source/AnalyseTool.Extensions/Features/*.cs).
// The types come from the C# records: wire.g.ts is generated, see its first lines.

import type { CommandName, ExtensionKind, ExtensionSummary, ExtensionTemplate } from "./wire.g";

export type {
  AddExtensionButtonRequest,
  AuthoringGuide,
  BuildExtensionResult,
  CompileDiagnostic,
  CreateExtensionFolderRequest,
  CreateExtensionRequest,
  ExtensionChange,
  ExtensionDiffRequest,
  ExtensionFile,
  ExtensionFileContent,
  ExtensionFileDiff,
  ExtensionFileRequest,
  ExtensionKind,
  ExtensionList,
  ExtensionRequest,
  ExtensionRoot,
  ExtensionRootRequest,
  ExtensionRoots,
  ExtensionSummary,
  ExtensionTemplate,
  ExtensionVersion,
  ExtensionVersionInfo,
  ExtensionVersions,
  ExtensionVersionsRequest,
  ExtensionZone,
  GitHubPreview,
  GitHubSource,
  InstallExtensionPackageRequest,
  MoveExtensionButtonRequest,
  PackageInstallResult,
  PinExtensionVersionRequest,
  ReloadExtensionsRequest,
  RemoveExtensionResult,
  RestoreExtensionVersionRequest,
  SaveExtensionVersionRequest,
  SaveExtensionVersionResult,
  SetExtensionEnabledRequest,
  SetExtensionPanelRequest,
  SharedFolder,
  UpdateExtensionButtonRequest,
  UpdateExtensionFolderRequest,
  WriteExtensionFileRequest,
} from "./wire.g";

export const extensionCommands = {
  GetExtensions: "GetExtensions",
  ReloadExtensions: "ReloadExtensions",
  CreateExtension: "CreateExtension",
  CreateExtensionFolder: "CreateExtensionFolder",
  AddExtensionButton: "AddExtensionButton",
  UpdateExtensionFolder: "UpdateExtensionFolder",
  UpdateExtensionButton: "UpdateExtensionButton",
  SetExtensionPanel: "SetExtensionPanel",
  MoveExtensionButton: "MoveExtensionButton",
  SetExtensionEnabled: "SetExtensionEnabled",
  RemoveExtension: "RemoveExtension",
  BuildExtension: "BuildExtension",
  GetAuthoringGuide: "GetAuthoringGuide",
  ListExtensionFiles: "ListExtensionFiles",
  ReadExtensionFile: "ReadExtensionFile",
  WriteExtensionFile: "WriteExtensionFile",
  DeleteExtensionFile: "DeleteExtensionFile",
  GetExtensionVersions: "GetExtensionVersions",
  SaveExtensionVersion: "SaveExtensionVersion",
  GetExtensionDiff: "GetExtensionDiff",
  RestoreExtensionVersion: "RestoreExtensionVersion",
  PinExtensionVersion: "PinExtensionVersion",
  GetExtensionRoots: "GetExtensionRoots",
  AddExtensionRoot: "AddExtensionRoot",
  RemoveExtensionRoot: "RemoveExtensionRoot",
  SetAuthoringRoot: "SetAuthoringRoot",
  InstallExtensionPackage: "InstallExtensionPackage",
  GetGitHubSources: "GetGitHubSources",
  PreviewGitHubSource: "PreviewGitHubSource",
  AddGitHubSource: "AddGitHubSource",
  UpdateGitHubSource: "UpdateGitHubSource",
  RemoveGitHubSource: "RemoveGitHubSource",
} as const satisfies Record<string, CommandName>;

// ---- Helpers --------------------------------------------------------------------------------------

export const kindLabels: Record<ExtensionKind, string> = {
  Source: "C# sources",
  Dll: "DLL",
  Page: "Page",
};

export const templateLabels: Record<ExtensionTemplate, { title: string; hint: string }> = {
  Command: { title: "Command", hint: "A button that runs C# in Revit." },
  CommandWithPage: { title: "Command with page", hint: "A button that opens an HTML page, which calls your C#." },
  Page: { title: "Page", hint: "A button that opens an HTML page, no C#." },
};

/** It only runs here: someone else changes it, on GitHub or in a folder of the organization. */
export function isReadOnly(extension: ExtensionSummary) {
  return extension.zone === "GitHub" || extension.zone === "Company";
}

/** Does a version id (full or short) name this version? */
export function sameVersion(a: string | null | undefined, b: string | null | undefined) {
  if (!a || !b) return false;
  const x = a.toLowerCase();
  const y = b.toLowerCase();
  return x.startsWith(y) || y.startsWith(x);
}
