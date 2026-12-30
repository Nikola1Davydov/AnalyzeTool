// Generated from the C# records of the commands — do not edit.
// Change the record, then run: UPDATE_WIRE_TYPES=1 dotnet run --project tests/AnalyseTool.Tests -c Release.R25
// (PowerShell: $env:UPDATE_WIRE_TYPES=1). The test WireTypes_AreCurrent fails while this file is behind.

/** Input of `AcceptModelTestFailures`. */
export interface AcceptModelTestFailuresRequest {
  /** The full id of the test. */
  testId: string;
  /** The keys of the cases (from the run's result); every current failure when absent. */
  keys?: string[] | null;
  /** Take the cases out of the baseline instead (all of them without keys). */
  remove?: boolean;
}

/** Input of `ActOnPage`. */
export interface ActOnPageRequest {
  /** Click — clicks the element; Type — replaces the text of a field (dates as 2026-12-30); Choose — chooses an option of a select; Press — presses a key. */
  action: PageActionKind;
  /** The number of the element from the last content, without the brackets. Optional for Press. */
  element?: number | null;
  /** Type: the text, empty to clear the field. Choose: the text of the option. Press: Enter, Tab, Escape, Space, Backspace, Delete, ArrowUp, ArrowDown, ArrowLeft, ArrowRight, Home, End, PageUp or PageDown. */
  text?: string | null;
  /** Answer a question of the page (confirm) with OK. Without it the answer is Cancel, and notes says what it asked. */
  acceptDialogs?: boolean;
}

/** The active view; `LevelId` is null for views without a generating level. */
export interface ActiveViewInfo {
  /** The view name. */
  name: string;
  /** The `ViewType` name. */
  type: string;
  /** The generating level of a plan; null otherwise. */
  levelId: number | null;
}

/** Input of `AddExtensionButton`. */
export interface AddExtensionButtonRequest {
  /** The id of the folder (extension). */
  id: string;
  /** The text of the button, e.g. «Renumber sheets». */
  name: string;
  /** What the button does: its tooltip and the description of its command. */
  description?: string | null;
  /** CommandWithPage (default): opens a page that calls its C# command; Command: runs C# directly; Page: a page without C#. */
  template?: ExtensionTemplate;
  /** A plugin.json folder only: its own ribbon tab. A button of a tab sits in the tab it is added to. */
  tab?: string | null;
  /** The panel: of the tab (made when new; the first one when absent), or of a plugin.json folder. */
  panel?: string | null;
}

/** Input of `AddGitHubSource`. */
export interface AddGitHubSourceRequest {
  /** The address, as for the preview. */
  link: string;
  /** The commit of the preview: what the user saw is what is installed. */
  commit: string;
}

/** What the About and Settings pages show. */
export interface AppInfo {
  /** The version of AnalyseTool. */
  version: string;
  /** The year of the running Revit. */
  revitVersion: string;
  /** CHANGELOG.md, markdown. */
  changelog: string;
  /** `%LOCALAPPDATA%\AnalyseTool`. */
  profileFolder: string;
  /** The MCP endpoint. */
  mcp: McpInfo;
  /** What the organization allows. */
  policy: PolicyInfo;
}

/** The authoring guide. */
export interface AuthoringGuide {
  /** LLM.md: the Sdk contract, the manifest, pages and the AT bridge. */
  markdown: string;
  /** Where LLM.md lies: next to the add-in, updated with it. */
  path: string;
}

/** A parameter that could not be added, and why. */
export interface BindProblemDto {
  /** The parameter name or GUID. */
  name: string;
  /** Why it was not added. */
  reason: string;
}

/** What `BindSharedParameters` did. */
export interface BindResult {
  /** Parameters newly added to the project. */
  added: string[];
  /** Parameters already in the project that got the categories added. */
  updated: string[];
  /** Parameters that could not be added, with the reason. */
  problems: BindProblemDto[];
}

/** The input of `BindSharedParameters`. */
export interface BindSharedParametersRequest {
  /** GUIDs of the shared parameters to add. */
  guids: string[];
  /** Category ElementIds (from GetBindingOptions). */
  categoryIds?: number[] | null;
  /** Instance parameter (true) or type parameter (false). */
  isInstance?: boolean;
  /** Properties-palette group (GroupTypeId from GetBindingOptions); default Data. */
  groupTypeId?: string | null;
}

/** A category a parameter can be bound to. */
export interface BindableCategoryDto {
  /** The category id. */
  id: number;
  /** The localised name. */
  name: string;
  /** `Model` or `Annotation`. */
  type: string;
}

/** What a parameter can be bound to in the open document. */
export interface BindingOptionsResult {
  /** The categories that accept bound parameters. */
  categories: BindableCategoryDto[];
  /** The groups a parameter can be placed in. */
  groups: ParameterGroupOptionDto[];
  /** The group to preselect (Data). */
  defaultGroup: string;
}

/** Input of `BrowseFile`. */
export interface BrowseFileRequest {
  /** The title of the dialog. */
  title?: string | null;
  /** A filter as Windows writes it, e.g. "Shared parameters|*.txt|All files|*.*". */
  filter?: string | null;
  /** A save dialog instead of an open one. */
  save?: boolean;
  /** The file or folder it starts at. */
  initial?: string | null;
}

/** Input of `BrowseFolder`. */
export interface BrowseFolderRequest {
  /** The title of the dialog. */
  title?: string | null;
  /** The folder it starts in. */
  initial?: string | null;
}

/** The path the user picked, or `null` when they cancelled. */
export interface BrowseResult {
  /** The full path. */
  path: string | null;
}

/** The result of `BuildExtension`. */
export interface BuildExtensionResult {
  /** The sources compile. */
  success: boolean;
  /** The errors and warnings. */
  diagnostics: CompileDiagnostic[];
  /** The extension after it was loaded with the new build. */
  extension: ExtensionSummary | null;
}

/** How a click ended. */
export interface ButtonRunResult {
  /** The command succeeded, or the page opened. */
  ok: boolean;
  /** What the command returned, as text; `null` when there is nothing to show. */
  text: string | null;
  /** Why it failed. */
  error: string | null;
  /** How long the command took; 0 for a page. */
  elapsedMilliseconds: number;
  /** The button opened a page (a window) instead of running a command. */
  openedPage: boolean;
  /** A small page (`"dockable": true`) for the pane to show in a frame: its address. */
  pageUrl: string | null;
}

/** How one ribbon button is used. */
export interface ButtonStatistic {
  /** The id of its folder; `analysetool` for AnalyseTool's own buttons. */
  extension: string;
  /** The description of the folder, or its id. */
  extensionName: string;
  /** The text of the button. */
  button: string;
  /** The command it runs; `null` when it opens a page. */
  command: string | null;
  /** One of AnalyseTool's own buttons. */
  builtIn: boolean;
  /** It is on the ribbon now; `false` for a button of an extension that is off or gone. */
  onRibbon: boolean;
  /** Clicks since `Since`. */
  clicks: number;
  /** Clicks whose command failed. */
  failures: number;
  /** The first click. */
  firstClick: string | null;
  /** The last click. */
  lastClick: string | null;
  /** The message of the last failure. */
  lastError: string | null;
  /** When it failed. */
  lastErrorAt: string | null;
  /** The average time its command took; `null` when it never ran. */
  averageMilliseconds: number | null;
  /** Clicks per day, the oldest first, today last. */
  last30Days: number[];
}

/** The statistics of every button. */
export interface ButtonStatisticsResult {
  /** When the counting started: the first click, or the last reset. */
  since: string | null;
  /** All clicks. */
  totalClicks: number;
  /** Every button on the ribbon, and every button clicked before that is gone now; most clicked first. */
  buttons: ButtonStatistic[];
}

/** An item of `CountElementsByCategory`. */
export interface CategoryCount {
  /** The category name. */
  category: string;
  /** The number of elements. */
  count: number;
}

/** A model category that has instances. */
export interface CategoryInstanceCount {
  /** The localised name a person sees. */
  name: string;
  /** The `BuiltInCategory` a command should be given. */
  builtInCategory: string;
  /** How many instances. */
  count: number;
}

/** A parameter available on a category, sampled from a representative element. */
export interface CategoryParameterInfo {
  /** The id `SetDataToParameters` takes: a negative `BuiltInParameter` value or the `ParameterElement` id. */
  id: number;
  /** The `BuiltInParameter` name; absent for shared and project parameters. */
  builtInParameter?: string;
  /** The localised name. */
  name: string;
  /** The storage type. */
  storageType: string;
  /** What the value means: `length`, `area`, `number`, `string`… */
  spec?: string;
  /** The document unit of a measurable spec; absent otherwise. */
  unit?: string;
  /** Whether the parameter can be written. */
  isReadOnly: boolean;
  /** Whether it is a type parameter. */
  isType: boolean;
}

/** What `GetCategoryParameters` answers: the resolved category, its parameters, or an error with suggestions. */
export interface CategoryParametersResult {
  /** The localised category name. */
  category: string | null;
  /** The `BuiltInCategory` name. */
  builtInCategory: string | null;
  /** How many parameters. */
  count: number;
  /** The parameters. */
  parameters: CategoryParameterInfo[];
  /** Why nothing was answered, if so. */
  error: string | null;
  /** Category names close to an unknown one; absent otherwise. */
  didYouMean?: string[];
}

/** The result of `ClearGeometry`. */
export interface ClearGeometryResult {
  /** How many geometries were removed. */
  removed: number;
}

/** A compiler error or warning, with where it is. */
export interface CompileDiagnostic {
  /** The file, relative to the extension folder. */
  file: string;
  /** The line, from 1. */
  line: number;
  /** The column, from 1. */
  column: number;
  /** `error` or `warning`. */
  severity: string;
  /** The compiler code, e.g. CS0103. */
  code: string;
  /** The message. */
  message: string;
}

/** Input of `CreateExtensionFolder`. */
export interface CreateExtensionFolderRequest {
  /** The name of the folder, e.g. «Sheets». */
  name: string;
  /** What its buttons are for. */
  description?: string | null;
  /** The id; derived from the name when absent. Letters, digits, '.', '-', '_'. */
  id?: string | null;
  /** A first panel of the tab; one is made with the first button when absent. */
  panel?: string | null;
  /** Not used: the tab is the folder this creates. */
  tab?: string | null;
  /** One of the user's folders of extensions; the authoring folder when absent. */
  root?: string | null;
}

/** Input of `CreateExtension`. */
export interface CreateExtensionRequest {
  /** The text of the ribbon button, e.g. «Count walls». */
  name: string;
  /** What the button does; becomes the tooltip and the command description. */
  description?: string | null;
  /** The id; derived from the name when absent. Letters, digits, '.', '-', '_'. */
  id?: string | null;
  /** CommandWithPage (default): a button that opens an HTML page calling its C# command; Command: a button that runs C# directly; Page: a page without C#. */
  template?: ExtensionTemplate;
  /** The panel of the tab; the first panel of the tab, or the tab name, when absent. */
  panel?: string | null;
  /** One of the user's folders of extensions; the authoring folder when absent. */
  root?: string | null;
  /** The tab: the id of one (e.g. «sheets.tab») or a name; a tab of that name is made when there is none. The button's name when absent. */
  tab?: string | null;
}

/** The input of `CreateFillPattern`. */
export interface CreateFillPatternRequest {
  /** The name of the pattern. */
  name: string;
  /** The families of parallel lines, in millimetres and degrees, as in a .pat file: a line through (originX, originY) at the angle, repeated every offset, its dashes moved by shift each time. segments: dash, gap, dash, gap …, all positive; empty for a solid line. Bricks 250 x 75: {angle 0, offset 75} and {angle 90, offset 125, shift 75, segments [75, 75]}. */
  grids: HatchGrid[];
  /** true: a model pattern, millimetres in the building. false (default): a drafting pattern, millimetres on paper. */
  isModel?: boolean;
  /** How a drafting pattern lies: View (default), Element or Readable. A model pattern always follows its element. */
  orientation?: HatchOrientation;
  /** Give the pattern of this name new lines instead of failing with fill_pattern_exists: everything that uses it changes. Ask the user first. */
  overwrite?: boolean;
}

/** The result of `CreateFillPattern`. */
export interface CreateFillPatternResult {
  /** The pattern. */
  pattern: FillPatternInfo;
  /** It was there before and has new lines now. */
  replaced: boolean;
}

/** Input of `CreateModelTestSuite`. */
export interface CreateModelTestSuiteRequest {
  /** The name of the suite, e.g. 'BEP Project X'. */
  name: string;
  /** The id of the folder; made from the name when absent. */
  id?: string | null;
  /** What the suite checks. */
  description?: string | null;
  /** An existing folder (extension id) to add the suite to — a project holds many suites; a new folder when absent. */
  extension?: string | null;
  /** What the suite starts from. Examples (default): three small tests to change, one of each kind; ModelHealth: ready to run on any model — Revit warnings, duplicates, links and CAD, levels and grids pinned, rooms, sheets, views and their templates, tags of the open plan, in-place families, groups, duplicate types, what to purge, project information, file size; Naming: names as a BIM standard wants them — no leftovers of copying (Copy 1, (1)), no Generic types placed, sheet, view, room, family and material names, with office masks skipped until set. */
  template?: ModelTestTemplate;
}

/** An element with all its parameters — the heavy, page-shaped listing of `GetDataByCategoryName`. */
export interface DataElement {
  /** The element name. */
  name: string;
  /** The element id. */
  id: number;
  /** The name of the element's level; empty when it has none. */
  level: string;
  /** Whether the element is a type. */
  isElementType: boolean;
  /** The id of its type; -1 when it has none. */
  elementTypeId: number;
  /** The localised category name. */
  categoryName: string | null;
  /** Every parameter of the element. */
  parameters: ParameterData[];
}

/** The result of `GetDocumentData`. */
export interface DocumentData {
  /** The document title. */
  name: string;
  /** The document's `CreationGUID`; it survives «Save As», so a copy has the same one. */
  id: string;
}

/** The result of `GetActiveDocument`. */
export interface DocumentSummary {
  /** The document key from `GetKey`. */
  key: string;
  /** The document title. */
  title: string;
}

/** A lean element for AI callers and lists: identity, family, type, and only the parameters the caller asked for. */
export interface ElementItem {
  /** The element id. */
  id: number;
  /** The element name. */
  name: string;
  /** The localised category name. */
  category: string;
  /** The `BuiltInCategory` name (`OST_Walls`); absent for a category that is not built in. */
  builtInCategory?: string;
  /** The level name; empty when the element has none. */
  level: string;
  /** The level id — the join to `GetModelOverview.levels`; absent when the element has no level. */
  levelId?: number;
  /** Whether the element is a type. */
  isType: boolean;
  /** The owning family; absent for system families, which have no Family element. */
  familyId?: number;
  /** The family name, system families included. */
  familyName?: string;
  /** The type name: its own for a type, its type's for an instance. */
  typeName?: string;
  /** Name → value of the requested parameters; absent when none were requested. */
  parameters?: Record<string, string>;
}

/** An element as a caller sees it: enough to name it and to select it again. */
export interface ElementSummary {
  /** The element id (`Value`). */
  id: number;
  /** The category name, if the element has one. */
  category: string | null;
  /** The element name. */
  name: string;
}

/** What a category query answered: the count before the limit beside what was returned, an error with suggestions for an unknown category instead of an empty list, and which kind was answered. */
export interface ElementsResult {
  /** The resolved localised category name; null when it was not resolved. */
  category: string | null;
  /** `instances`, `types` or `all`. */
  elementKind: string;
  /** The matches before the limit. */
  count: number;
  /** How many elements the answer holds. */
  returned: number;
  /** The elements. */
  elements: ElementItem[];
  /** Why nothing was answered, if so. */
  error: string | null;
  /** Category names close to an unknown one; absent otherwise. */
  didYouMean?: string[];
}

/** A file changed since the last saved version. */
export interface ExtensionChange {
  /** The path relative to the extension folder, with `/`. */
  file: string;
  /** `added`, `modified`, `deleted` or `renamed`. */
  state: string;
}

/** Input of `GetExtensionDiff`. */
export interface ExtensionDiffRequest {
  /** The id of the extension. */
  id: string;
  /** The older version; the version before 'to' when absent. */
  from?: string | null;
  /** The newer version; the current files when absent. */
  to?: string | null;
}

/** A file of an extension. */
export interface ExtensionFile {
  /** Relative to the extension folder, with `/`. */
  path: string;
  /** In bytes. */
  size: number;
  /** When it last changed (UTC). */
  modified: string;
}

/** A text file of an extension. */
export interface ExtensionFileContent {
  /** Relative to the extension folder. */
  path: string;
  /** The text. */
  content: string;
}

/** One file of a comparison of two states of an extension. */
export interface ExtensionFileDiff {
  /** The path relative to the extension folder, with `/`. */
  file: string;
  /** `added`, `modified` or `deleted`. */
  state: string;
  /** The text before; `null` when the file did not exist or is binary. */
  before: string | null;
  /** The text after; `null` when the file is gone or is binary. */
  after: string | null;
  /** The file is not text: only the fact that it changed is known. */
  binary: boolean;
}

/** Input of `ReadExtensionFile`. */
export interface ExtensionFileRequest {
  /** The id of the extension. */
  id: string;
  /** The file, relative to the extension folder, e.g. src/CountWalls.cs or plugin.json. */
  path: string;
}

/** How the commands of an extension come to be. */
export type ExtensionKind = "Source" | "Dll" | "Page";

/** The extensions and the folders that could not be read. */
export interface ExtensionList {
  /** The Revit year they are loaded for. */
  revitVersion: string;
  /** Every extension found. */
  extensions: ExtensionSummary[];
  /** Folders with a `plugin.json` that cannot be read, with the reason. */
  brokenFolders: Record<string, string>;
}

/** Input of commands that act on one extension. */
export interface ExtensionRequest {
  /** The id of the extension. */
  id: string;
}

/** A folder that holds extension folders. */
export interface ExtensionRoot {
  /** The full path. */
  path: string;
  /** Who owns its extensions. */
  zone: ExtensionZone;
  /** A root of AnalyseTool itself, which cannot be removed from the list of folders. */
  isDefault: boolean;
}

/** Input of the commands on one folder of extensions. */
export interface ExtensionRootRequest {
  /** The full path of the folder. */
  path: string;
}

/** The folders of extensions. */
export interface ExtensionRoots {
  /** Every folder: the two built-in ones and the user's. */
  roots: ExtensionRoot[];
  /** Where new extensions are created. */
  authoringRoot: string;
}

/** An extension as the pages and AI clients see it. */
export interface ExtensionSummary {
  /** The id; the prefix of its command names. */
  id: string;
  /** The text of its first button, otherwise the id. */
  name: string;
  /** What it does. */
  description: string | null;
  /** The version the author gave it. */
  version: string;
  /** The author. */
  publisher: string | null;
  /** The folder. */
  directory: string;
  /** `Dev` — the user's own; `Managed` — an installed package; `GitHub` — shared on GitHub, `Company` — of the organization: these only run here. */
  zone: ExtensionZone;
  /** `Source` — C# sources AnalyseTool compiles; `Dll` — a prebuilt DLL; `Page` — no commands. */
  kind: ExtensionKind;
  /** The user has not turned it off. */
  enabled: boolean;
  /** This Revit can load its commands. */
  compatible: boolean;
  /** Its commands in the pipeline. */
  commands: string[];
  /** The texts of its ribbon buttons. */
  buttons: string[];
  /** Why something did not load. */
  errors: string[];
  /** The compiler's errors and warnings. */
  diagnostics: CompileDiagnostic[];
  /** The pinned version that is loaded; `null` for the current files. */
  loadedVersion: string | null;
  /** The current sources do not compile; an earlier build is loaded. */
  usesOlderBuild: boolean;
}

/** What a new extension starts with. */
export type ExtensionTemplate = "Command" | "CommandWithPage" | "Page";

/** A saved version of an extension: a git commit. */
export interface ExtensionVersion {
  /** The commit id. */
  id: string;
  /** The first seven characters of the id. */
  shortId: string;
  /** What the user wrote when saving. */
  message: string;
  /** Who saved it. */
  author: string;
  /** When. */
  time: string;
}

/** The versions of an extension at a glance. */
export interface ExtensionVersionInfo {
  /** Git can be used. */
  available: boolean;
  /** Why it cannot. */
  unavailableReason: string | null;
  /** The folder has saved versions. */
  hasHistory: boolean;
  /** The files changed since the latest version. */
  changes: ExtensionChange[];
  /** The latest version. */
  latest: ExtensionVersion | null;
  /** The version the extension is pinned to. */
  pinned: ExtensionVersion | null;
  /** The version whose code is loaded: the pinned one, or `null` for the current files. */
  loadedVersion: string | null;
}

/** The versions of an extension: the summary and the history. */
export interface ExtensionVersions {
  /** Whether there is a history, what changed, the latest and the pinned version. */
  info: ExtensionVersionInfo;
  /** The saved versions, newest first. */
  history: ExtensionVersion[];
}

/** Input of `GetExtensionVersions`. */
export interface ExtensionVersionsRequest {
  /** The id of the extension. */
  id: string;
  /** Only the versions that changed this file, relative to the folder. */
  file?: string | null;
  /** At most this many versions; 100 by default. */
  limit?: number;
}

/** Where an extension folder comes from: the user's own folders, packages the manager installed, or a repository on GitHub. */
export type ExtensionZone = "Managed" | "Dev" | "GitHub" | "Company";

/** A parameter of a type with its display value. */
export interface FamilyParameterInfo {
  /** The localised name. */
  name: string;
  /** The value as Revit displays it; empty when it has none. */
  value: string;
  /** The parameter id — tells two parameters of one name apart; what `SetDataToParameters` takes. */
  id: number;
  /** The `BuiltInParameter` name; absent for shared and project parameters. */
  builtInParameter?: string;
  /** What the value means: `length`, `area`, `number`, `string`… */
  spec?: string;
  /** The document unit of a measurable spec; absent otherwise. */
  unit?: string;
}

/** A fill pattern of the document. */
export interface FillPatternInfo {
  /** Its element id. */
  id: number;
  /** Its name. */
  name: string;
  /** A model pattern; else a drafting one. */
  isModel: boolean;
}

/** Input of `FixModelTestCases`. */
export interface FixModelTestCasesRequest {
  /** The full id of the test whose repair runs. */
  testId: string;
  /** The keys of the cases to repair (from the run's result); every new failure when absent. */
  keys?: string[] | null;
}

/** A box of `ShowGeometryRequest`. */
export interface GeometryBox {
  /** The corner with the smallest coordinates. */
  min: number[];
  /** The corner with the largest coordinates. */
  max: number[];
}

/** A line segment of `ShowGeometryRequest`. */
export interface GeometryLine {
  /** The start point. */
  from: number[];
  /** The end point. */
  to: number[];
}

/** The input of `GetCategoryParameters`. */
export interface GetCategoryParametersRequest {
  /** Language-independent BuiltInCategory name, e.g. "OST_Walls" — preferred. GetModelOverview.categories lists the ones with elements. */
  builtInCategory?: string | null;
  /** Localised category name as shown in Revit (e.g. "Wände" on a German model), when builtInCategory is not given. */
  category?: string | null;
}

/** The input of `GetDataByCategoryName`. */
export interface GetDataByCategoryNameRequest {
  /** The localised category name as `GetCategoriesInRevit` returns it: «Wände», not «Walls». */
  categoryName?: string;
}

/** The input of `GetElements`. */
export interface GetElementsRequest {
  /** Revit category name, LOCALISED — e.g. "Wände", not "Walls". Get the exact spelling from GetModelOverview (categoryCounts) or GetCategoriesInRevit. Alternatively pass builtInCategory and skip the language question. */
  category?: string | null;
  /** Language-independent category, e.g. "OST_Walls" or "OST_Planting". Preferred over 'category' when you know it: it means the same thing on every install. Wins if both are given. */
  builtInCategory?: string | null;
  /** "instances" (default) — placed elements; "types" — the type palette; "all" — both. Defaults to instances because system types sort first by id and would otherwise fill a limited answer before a single placed element appeared. */
  elementKind?: string | null;
  /** Optional: return only these parameters' values per element (use GetCategoryParameters to discover names). Omit to return elements without parameter values. */
  parameterNames?: string[] | null;
  /** Optional: keep elements whose OWN name, family name or type name contains this text (case-insensitive). Use familyNameContains or typeNameContains to be precise. */
  nameContains?: string | null;
  /** Optional: keep elements whose FAMILY name contains this text (case-insensitive) — including system families such as "Basiswand". */
  familyNameContains?: string | null;
  /** Optional: keep elements whose TYPE name contains this text (case-insensitive). */
  typeNameContains?: string | null;
  /** Optional: cap the number of elements returned. 'count' still reports how many matched, so a capped answer is never mistaken for a complete one. */
  limit?: number | null;
}

/** Input of `GetGitHubSources`. */
export interface GetGitHubSourcesRequest {
  /** Ask GitHub for updates now; otherwise at most once a day. */
  check?: boolean;
}

/** The input of `GetParameterReport`. */
export interface GetParameterReportRequest {
  /** Parameters to evaluate. */
  parameters?: ParameterRef[] | null;
  /** How many of the most frequent values to list per parameter (1–100, default 10). */
  topValues?: number;
}

/** The input of `GetSelection`. */
export interface GetSelectionRequest {
  /** Describe only the first N elements; all of them when omitted. */
  limit?: number | null;
}

/** The input of `GetSharedParameterFile`. */
export interface GetSharedParameterFileRequest {
  /** Full path of the file to read; omit for the file Revit currently uses. */
  path?: string | null;
}

/** The input of `GetTypeParameters`. */
export interface GetTypeParametersRequest {
  /** Revit ElementIds of the types, e.g. from GetElements with elementKind "types". */
  typeIds?: number[] | null;
}

/** What a link leads to, before anything of it is installed. */
export interface GitHubPreview {
  /** `owner/repo`. */
  repository: string;
  /** Its page. */
  url: string;
  /** The commit that was looked at: adding takes exactly this one. */
  commit: string;
  /** The first line of its message. */
  message: string;
  /** When it was made. */
  committedAt: string | null;
  /** What it brings. */
  folders: SharedFolder[];
  /** What the user should know: buttons that are skipped, folders without files. */
  notes: string[];
  /** The repository is added already. */
  alreadyAdded: boolean;
}

/** A repository whose buttons are installed. */
export interface GitHubSource {
  /** `owner/repo`. */
  repository: string;
  /** Its page. */
  url: string;
  /** The branch it follows; `null` for the default one. */
  branch: string | null;
  /** The folder of the repository it follows; `null` for all of it. */
  path: string | null;
  /** Where it is installed. */
  directory: string;
  /** The installed commit. */
  commit: string;
  /** The first line of its message. */
  message: string;
  /** When it was made. */
  committedAt: string | null;
  /** When it was installed. */
  installedAt: string;
  /** GitHub has a newer commit. */
  updateAvailable: boolean;
  /** The first line of the message of that commit. */
  latestMessage: string | null;
  /** When GitHub was asked last. */
  checkedAt: string | null;
  /** Why the last question got no answer. */
  checkError: string | null;
  /** What it brings. */
  folders: SharedFolder[];
  /** Buttons that are skipped, folders without files. */
  notes: string[];
}

/** Input of the commands on one added repository. */
export interface GitHubSourceRequest {
  /** The repository: owner/repo. */
  repository: string;
}

/** One family of parallel lines of a fill pattern, as a `.pat` file and Revit describe it. */
export interface HatchGrid {
  /** The direction of the lines, degrees from the horizontal. */
  angle: number;
  /** A point of the first line, where its first dash starts. */
  originX: number;
  /** See `OriginX`. */
  originY: number;
  /** How far the dashes of the next line move along it. */
  shift: number;
  /** The distance to the next line; not zero. */
  offset: number;
  /** Dash, gap, dash, gap …, all positive; a dash of 0 is a dot. Empty for a solid line. */
  segments: number[];
}

/** A line piece in the plane of the view, millimetres. */
export interface HatchLine {
  x1: number;
  y1: number;
  x2: number;
  y2: number;
}

/** How a drafting pattern lies on its element. */
export type HatchOrientation = "View" | "Element" | "Readable";

/** An imported or linked file instance. */
export interface ImportInfo {
  /** The instance id. */
  id: number;
  /** The instance name. */
  name: string;
}

/** The input of `InspectElement`. */
export interface InspectElementRequest {
  /** The element id (`Value`). */
  id: number;
  /** A nested object of the element: property names joined by dots, numbers for items of collections. */
  path?: string | null;
  /** How many items of a collection to list; 20 when omitted. */
  limit?: number | null;
}

/** The result of `InspectElement`. */
export interface InspectElementResult {
  /** The element id. */
  id: number;
  /** The path inspected; empty for the element itself. */
  path: string;
  /** The full name of the type of what was inspected. */
  type: string;
  /** The number of items, when it is a collection. */
  count: number | null;
  /** Its properties, or the first items of a collection. */
  members: InspectedMember[];
  /** The parameters, when it is the element itself. */
  parameters: InspectedParameter[] | null;
}

/** A property, or an item of a collection, of what `InspectElement` inspected. */
export interface InspectedMember {
  /** The property name, or `[index]`. */
  name: string;
  /** The type of the value, short. */
  type: string;
  /** A number, string, enum name, `[x, y, z]`, or the first references of a collection of elements. */
  value: unknown;
  /** The element the value refers to: inspect it by its id. */
  reference: InspectedReference | null;
  /** The path to read the value itself, for nested objects and collections. */
  path: string | null;
  /** The number of items, for collections. */
  count: number | null;
  /** Why there is no value: the property throws, or it is read only by path. */
  note: string | null;
}

/** A parameter of an element. */
export interface InspectedParameter {
  /** The parameter name, as the user sees it. */
  name: string;
  /** The value as the user sees it, with units; `null` when the parameter has none. */
  value: unknown;
  /** String, Integer, Double or ElementId. */
  storage: string;
  /** Whether the parameter cannot be changed. */
  readOnly: boolean;
  /** The element an ElementId parameter refers to. */
  reference: InspectedReference | null;
}

/** An element a value refers to. */
export interface InspectedReference {
  /** The element id; for a category, the id of the category. */
  id: number;
  /** The class of the element, short; `null` when it is not in the document. */
  type: string | null;
  /** The element name. */
  name: string | null;
}

/** Input of `InstallExtensionPackage`. */
export interface InstallExtensionPackageRequest {
  /** The full path of the .zip package. */
  path: string;
  /** Replace an installed version. */
  overwrite?: boolean;
}

/** The input of `IsolationInRevit`. */
export interface IsolationInRevitRequest {
  /** Element ids (Revit ElementId values) to isolate in the active view. */
  elementIds?: number[] | null;
}

/** The outcome of a temporary isolate in the active view. */
export interface IsolationResult {
  /** Whether the view now isolates the elements. */
  ok: boolean;
  /** How many elements were isolated. */
  isolated: number;
  /** Why nothing was isolated, if so. */
  error: string | null;
  /** Revit warnings the transaction resolved. */
  warnings: TransactionWarning[];
}

/** One level, with its elevation in the model's display units. */
export interface LevelInfo {
  /** The level id. */
  id: number;
  /** The level name. */
  name: string;
  /** The elevation in `DisplayUnits`. */
  elevation: number;
}

/** A Revit link or a linked CAD file. */
export interface LinkInfo {
  /** The instance id. */
  id: number;
  /** The instance name. */
  name: string;
}

/** The linked content of a document. */
export interface LinksResult {
  /** The Revit link instances. */
  revitLinks: LinkInfo[];
  /** The linked (not imported) CAD instances. */
  cadLinks: LinkInfo[];
}

/** A picture as the result of a command: over MCP it becomes an image the AI client looks at, not JSON. */
export interface McpImage {
  /** The image file, for example a PNG. */
  data: string;
  /** The media type of `Data`, for example `image/png`. */
  mimeType: string;
  /** A text that goes with the image: what it shows. */
  caption: string | null;
}

/** The MCP endpoint as the settings page shows it. */
export interface McpInfo {
  /** The user's choice; the default (null) is on in Debug, off in Release. */
  enabled: boolean;
  /** `off`, `listening` or `portBusy`. */
  state: "off" | "listening" | "portBusy";
  /** The address of the endpoint. */
  url: string;
  /** The `claude mcp add …` command, while it listens. */
  claudeCode: string | null;
  /** The file with the address and the token. */
  connectionFile: string;
  /** The server name for a client configuration: one for every Revit version. */
  name: string | null;
  /** The bearer token, while it listens: the pages build the configuration of other clients with it. */
  token: string | null;
  /** The folder of the plugin for Claude Code and Codex next to the add-in (a marketplace to add), when it is there. */
  claudePlugin: string | null;
  /** AI clients may run any C#. */
  scripting: boolean;
  /** AI clients may use the pages of the user's buttons. */
  pages: boolean;
}

/** What a session needs to know before its first real question. */
export interface ModelOverview {
  /** The document title. */
  title: string;
  /** The Revit version number. */
  revitVersion: string;
  /** The UI language of Revit. */
  language: string;
  /** The display unit of lengths (`millimeters`…); every length here is in it. */
  displayUnits: string;
  /** Whether the document is workshared. */
  isWorkshared: boolean;
  /** The active view; null when there is none. */
  activeView: ActiveViewInfo | null;
  /** The levels, bottom to top. */
  levels: LevelInfo[];
  /** Localised category name → instance count; a category without instances is absent. */
  categoryCounts: Record<string, number>;
  /** The same counts with the `BuiltInCategory`, most first. */
  categories: CategoryInstanceCount[];
  /** Whether the model has topography instances. */
  hasTopography: boolean;
}

/** What a change of the baseline did. */
export interface ModelTestBaselineResult {
  /** The test. */
  testId: string;
  /** How many accepted failures the test has now on this model. */
  accepted: number;
  /** The file that holds them. */
  file: string;
}

/** A failing, broken or undecided case of a test: one element, or the model. */
export interface ModelTestCase {
  /** Identifies the case across runs: what the baseline keeps. */
  key: string;
  /** `failed`, `error` (the test threw) or `inconclusive`. */
  status: "failed" | "error" | "inconclusive";
  /** What is wrong. */
  message: string;
  /** The element; `null` for a case of the whole model. */
  elementId: number | null;
  /** The element for people: category, name, type. */
  label: string | null;
  /** Other elements involved. */
  related: number[];
  /** The failure was accepted: it does not fail the test. */
  inBaseline: boolean;
  /** A point to show, [x, y, z] in feet. */
  point: number[] | null;
  /** A box to show, [minX, minY, minZ, maxX, maxY, maxZ] in feet. */
  box: number[] | null;
  /** The value a rule found on the element, as Revit shows it; `null` when it has none. */
  value: string | null;
  /** `set`, `empty` or `missing` (the element has no such parameter) for a case of a rule; `null` for code. */
  valueState: "set" | "empty" | "missing" | null;
}

/** What a repair did. */
export interface ModelTestFixResult {
  /** The test. */
  testId: string;
  /** How many elements were repaired. */
  fixed: number;
  /** Why the others were not. */
  problems: string[];
}

/** A test as the page and AI clients list it. */
export interface ModelTestInfo {
  /** The full id: `<suite id>/<test id>`. */
  id: string;
  /** The name shown. */
  name: string;
  /** What it checks: `Doors · Fire Rating · not empty`. */
  description: string;
  /** `Rule`, `Check` or `Model`. */
  kind: "Rule" | "Check" | "Model";
  /** `Info`, `Warning` or `Error`. */
  severity: "Info" | "Warning" | "Error";
  /** Labels for filtering, `name=value`. */
  traits: string[];
  /** Runs only when slow tests are asked for. */
  slow: boolean;
  /** Why it does not run; `null` when it runs. */
  skip: string | null;
  /** Where it is written, relative to the extension folder. */
  file: string;
  /** The line, from 1; 0 when unknown. */
  line: number;
  /** The label of its repair; `null` without one. */
  fix: string | null;
  /** The categories it runs over; empty for a class or the whole model. */
  categories: RevitName[];
  /** The element class it runs over (`Room`); `null` for categories. */
  elementClass: string | null;
  /** The parameter a rule checks; `null` for code or another value. */
  parameter: RevitName | null;
  /** The parameter is one of the element's type. */
  typeParameter: boolean;
  /** What a rule checks when it is not a parameter: `Type name`, a label of the author. */
  value: string | null;
  /** The conditions of a rule: `not empty, unique`. */
  checks: string | null;
  /** The elements are filtered further in code (`Where`). */
  filtered: boolean;
}

/** The model tests there are. */
export interface ModelTestList {
  /** The suites, by extension. */
  suites: ModelTestSuiteInfo[];
}

/** How far a run of model tests is: sent to the pages before every test and once at the end. */
export interface ModelTestProgress {
  /** How many tests have run. */
  done: number;
  /** How many the run has. */
  total: number;
  /** The test running now; `null` at the end. */
  testId: string | null;
  /** Its name, as Revit names its categories and parameters. */
  test: string | null;
  /** The suite it belongs to. */
  suite: string | null;
}

/** What one test found. */
export interface ModelTestResult {
  /** The test. */
  testId: string;
  /** `passed` (nothing new failed: accepted failures do not count), `failed`, `error` (the test threw), `inconclusive` or `skipped`. */
  status: "passed" | "failed" | "error" | "inconclusive" | "skipped";
  /** How many elements it looked at (1 for a test of the model). */
  checked: number;
  /** How many cases failed, accepted ones included. */
  failed: number;
  /** How many failed cases are not in the baseline. */
  new: number;
  /** How many failed cases are accepted. */
  baseline: number;
  /** How many accepted cases no longer fail: the baseline can shrink. */
  resolved: number;
  /** How many cases Revit could not tell. */
  inconclusive: number;
  /** How many times the test threw. */
  errors: number;
  /** Why it was skipped. */
  skip: string | null;
  /** The cases that did not pass, new failures first; at most the limit of the run. */
  cases: ModelTestCase[];
  /** There were more cases than `Cases` holds. */
  truncated: boolean;
  /** How long it took. */
  milliseconds: number;
}

/** A run of tests on a model. */
export interface ModelTestRun {
  /** The model's title. */
  model: string;
  /** The key its baseline and history are filed under. */
  modelKey: string;
  /** When it ran. */
  at: string;
  /** How long it took. */
  milliseconds: number;
  /** Who started it: `page`, `watch`, `mcp`. */
  trigger: string;
  /** Every test that runs by default ran, on every element: only such runs make the trend. */
  full: boolean;
  /** The counts. */
  totals: ModelTestTotals;
  /** A result per test that was asked for. */
  results: ModelTestResult[];
  /** The counts of earlier full runs, oldest first, this one last when it is full. */
  trend: ModelTestTrendPoint[];
}

/** How one model test has run. */
export interface ModelTestStatistic {
  /** The full id of the test. */
  testId: string;
  /** Its name. */
  test: string;
  /** The name of its suite. */
  suite: string;
  /** The name of its folder (extension). */
  folder: string;
  /** It is still declared; `false` for a test that is gone or renamed. */
  exists: boolean;
  /** How many times it ran. */
  runs: number;
  /** Runs with new failures. */
  failed: number;
  /** Runs in which the test threw: a bug in the test. */
  errors: number;
  /** Runs in which Revit could not tell. */
  inconclusive: number;
  /** The status of the last run. */
  lastStatus: "passed" | "failed" | "error" | "inconclusive" | "skipped" | null;
  /** When it ran last. */
  lastRun: string | null;
  /** New failures of the last run. */
  lastNew: number;
  /** The message of the last time the test threw. */
  lastError: string | null;
  /** The average time of a run. */
  averageMilliseconds: number | null;
  /** Runs per day, the oldest first, today last. */
  last30Days: number[];
}

/** The statistics of the model tests. */
export interface ModelTestStatisticsResult {
  /** When the counting started. */
  since: string | null;
  /** Runs of tests (one Run all is one run). */
  runs: number;
  /** Every test that ran, most run first. */
  tests: ModelTestStatistic[];
}

/** A suite of tests. */
export interface ModelTestSuiteInfo {
  /** The id: `<extension id>.<class>`. */
  id: string;
  /** The name shown. */
  name: string;
  /** The extension it comes from: its versions are the suite's versions. */
  extensionId: string;
  /** The name of that extension: the folder the Tests tab shows the suite in. */
  extensionName: string;
  /** The extension folder: the files of the tests are relative to it. */
  directory: string;
  /** Its tests in the order declared. */
  tests: ModelTestInfo[];
  /** Someone else changes it — the tests AnalyseTool ships, an installed package, GitHub or a folder of the organization: it runs and its failures can be accepted, but no suite is added to it here. */
  readOnly: boolean;
}

/** What a new suite of model tests starts with. */
export type ModelTestTemplate = "Examples" | "ModelHealth" | "Naming";

/** The counts of a run. */
export interface ModelTestTotals {
  tests: number;
  passed: number;
  failed: number;
  errors: number;
  inconclusive: number;
  skipped: number;
  newCases: number;
  baselineCases: number;
  inconclusiveCases: number;
}

/** A point of the trend: the counts of an earlier full run of the same model. */
export interface ModelTestTrendPoint {
  /** When it ran. */
  at: string;
  /** New failures then. */
  newCases: number;
  /** Accepted failures then. */
  baselineCases: number;
  /** Failing tests then. */
  failed: number;
}

/** Input of `MoveExtensionButton`. */
export interface MoveExtensionButtonRequest {
  /** The id of the folder the button is in. */
  id: string;
  /** The text of the button. */
  button: string;
  /** The panel it goes to. */
  panel: string;
  /** The button it goes before; the end of the panel when absent. */
  before?: string | null;
  /** Another folder of the user it moves to; the same folder when absent. */
  toId?: string | null;
}

/** Input of `OpenButtonPage`. */
export interface OpenButtonPageRequest {
  /** The button: <extension>/<name>, e.g. "sheets.renumber/Renumber". */
  key: string;
  /** Show the user what you do: a pointer goes to the element and the text comes letter by letter. On by default; off is about a second faster per action. */
  animate?: boolean;
  /** true — over the AnalyseTool pane, next to the model; false — in a window of its own. Without it: where the button opens its page for the user. */
  inPane?: boolean | null;
}

/** Input of `OpenPath`. */
export interface OpenPathRequest {
  /** A folder or a file. */
  path: string;
}

/** Input of `OpenUrl`. */
export interface OpenUrlRequest {
  /** An http or https address. */
  url: string;
}

/** Input of `OpenWindow`. */
export interface OpenWindowRequest {
  /** The route of the page, e.g. /extensions/count-walls. */
  route: string;
  /** Show it in the dock pane instead of a window. */
  dock?: boolean;
}

/** The result of installing a package. */
export interface PackageInstallResult {
  /** The id of the extension. */
  id: string;
  /** The version in the package. */
  version: string;
  /** Where it is installed. */
  directory: string;
  /** An installed version was replaced. */
  replaced: boolean;
  /** It was installed already and `overwrite` was not asked for: nothing changed. */
  alreadyInstalled: boolean;
  /** The extension as loaded now. */
  extension: ExtensionSummary | null;
}

/** What to do on a page. */
export type PageActionKind = "Click" | "Type" | "Choose" | "Press";

/** What a page shows. */
export interface PageSnapshot {
  /** Its title. */
  title: string;
  /** Its text, line by line; what can be operated has a number: `[3] button "Run"`. */
  content: string;
  /** There is more than fits. */
  truncated: boolean;
  /** A command of the page still runs, or it still loads. */
  busy: boolean;
  /** The errors of its scripts since it was loaded. */
  errors: string[];
  /** What happened since the last read that the page does not show: its dialogs, a refused command. */
  notes: string[];
}

/** A button as the pane shows it. */
export interface PaneButton {
  /** Its key: `<extension>/<name>` — the key of its statistics and of the profile. */
  key: string;
  /** The text, line breaks as spaces. */
  name: string;
  /** What it does. */
  tooltip: string | null;
  /** A Segoe MDL2 Assets character, when the icon is `glyph:XXXX`. */
  glyph: string | null;
  /** A PNG icon of the folder as a data URL. */
  image: string | null;
  /** The command it runs; `null` when it opens a page. */
  command: string | null;
  /** The pulldown it sits in on the ribbon: a folder in the pane. */
  group: string | null;
  /** The ribbon tab it goes on. */
  tab: string | null;
  /** Its section of the folder: the panel of the tab. */
  panel: string | null;
  /** plugin.json keeps it off the ribbon (`"ribbon": false`); the «+» of the pane is the profile. */
  offRibbon: boolean;
  /** The JSON Schema of the input of its command, when it takes one and the button gives none: the pane builds a form. */
  input: unknown;
  /** Its page is a small interface, shown inside the pane; otherwise a page opens a window. */
  dockable: boolean;
  /** It opens a page. */
  hasPage: boolean;
  /** The compiler errors in the files of this button (its command, the commands its page calls). */
  problems: string[] | null;
  /** The error of its last run, when that run failed. */
  lastFailure: string | null;
  /** When it failed. */
  lastFailureAt: string | null;
  /** The folder of this button: its `<Name>.pushbutton\` in a tab, else its extension's; `null` for AnalyseTool's own. */
  directory: string | null;
}

/** A folder of buttons: AnalyseTool itself, or an extension. */
export interface PaneFolder {
  /** The folder id. */
  id: string;
  /** The description of the extension, or its id. */
  name: string;
  /** AnalyseTool's own buttons. */
  builtIn: boolean;
  /** The extension is on (its buttons work). */
  enabled: boolean;
  /** Load errors and compiler errors, as `file(line): message`. */
  problems: string[];
  /** Its clickable buttons. */
  buttons: PaneButton[];
  /** One of the user's folders: «+ New button» adds C# or a page to it (not AnalyseTool, not a package, not a DLL). */
  canAddButtons: boolean;
  /** What its buttons are for. */
  description: string | null;
  /** The folder on disk, to open in Explorer or an AI tool; `null` for AnalyseTool's own. */
  directory: string | null;
  /** The ribbon tab of its buttons: its name for a folder of the user, the author's for a package. */
  tab: string | null;
  /** The default panel of its buttons (`ui.panel`, else the name of the folder). */
  panel: string | null;
  /** Its sections in order: the panels of its tab. */
  panels: string[] | null;
  /** The tab is the package author's, not the folder name. */
  tabFromPackage: boolean;
  /** «Older buttons»: the folders of plugin.json (the 1.x layout) of the user, each a section with its own state; the folder itself holds all their buttons. */
  parts: PaneFolder[] | null;
  /** A DLL project (its author builds and edits it): the Revit years it ships a build for; `null` for any other folder. */
  dllBuilds: string[] | null;
  /** AnalyseTool's own folder: the tab of the user named «AnalyseTool» (`AnalyseTool.tab`), whose buttons go on the same tab of the ribbon. The built-in buttons live in the add-in folder, the user's in theirs. */
  userTab: PaneFolder | null;
  /** The repository on GitHub (`owner/repo`) its buttons come from: they only run here. */
  repository: string | null;
  /** Whether the organization gives it (a folder of the policy): its buttons only run here. */
  company: boolean;
}

/** Everything the pane shows. */
export interface PaneOverview {
  /** The Windows user, for the profile. */
  userName: string;
  /** This computer. */
  machineName: string;
  /** Where the profile is kept. */
  profileFile: string;
  /** AnalyseTool first, then the extensions with buttons. */
  folders: PaneFolder[];
}

/** The profile of the pane: favourites, tile size, order, theme. Kept in the AnalyseTool profile folder. */
export interface PaneProfileResult {
  /** The profile as the pane wrote it; `null` before the first save. */
  profile: unknown;
}

/** One parameter of an element, as plain data. */
export interface ParameterData {
  /** The parameter name, localised. */
  name: string;
  /** The parameter id: a negative `BuiltInParameter` value or the `ParameterElement` id. */
  id: number;
  /** The name of the element's level; empty when it has none. */
  level: string;
  /** The id of the element that carries the parameter. */
  elementId: number;
  /** Whether the element is a type. */
  isTypeParameter: boolean;
  /** Built-in, project or shared. */
  origin: ParameterOrigin;
  /** The value in the document's display units, as text. */
  value: string;
  /** The storage type: `String`, `Integer`, `Double`, `ElementId`, `None`. */
  storageType: string;
  /** Whether the parameter can be written. */
  isReadOnly: boolean;
}

/** A properties-palette group. */
export interface ParameterGroupOptionDto {
  /** The `GroupTypeId`, e.g. `autodesk.parameter.group:data`. */
  typeId: string;
  /** The localised label. */
  label: string;
}

/** Where a parameter comes from. */
export type ParameterOrigin = "Shared" | "Project" | "BuiltIn";

/** A parameter of `GetParameterReportRequest`. */
export interface ParameterRef {
  /** GUID of a shared parameter. */
  guid?: string | null;
  /** Name — used for a project parameter, which has no GUID. */
  name?: string | null;
}

/** A parameter of a set: by GUID (shared) or by name (project parameter). */
export interface ParameterRefDto {
  /** GUID of a shared parameter. */
  guid?: string;
  /** Parameter name — identifies a project parameter, labels a shared one. */
  name: string;
}

/** How well one parameter is filled. */
export interface ParameterReportDto {
  /** The parameter name. */
  name: string;
  /** The GUID of a shared parameter. */
  guid?: string;
  /** Instance or type parameter; a type parameter is counted per instance with its type's value. */
  isInstance: boolean;
  /** Elements that carry the parameter. */
  total: number;
  /** Of those, how many have a value. */
  filled: number;
  /** Filled against total per category. */
  categories: ReportCountDto[];
  /** Filled against total per level, bottom to top; elements without a level last. */
  levels: ReportCountDto[];
  /** The most frequent values, most frequent first. */
  values: ReportValueDto[];
  /** Elements whose value is not among the listed ones. */
  otherValuesCount: number;
  /** How many different values occur. */
  distinctValues: number;
  /** Why the parameter could not be evaluated, if it could not. */
  error?: string;
}

/** The report numbers of a document. */
export interface ParameterReportResult {
  /** The title of the evaluated document. */
  documentTitle: string;
  /** One entry per requested parameter, in request order. */
  parameters: ParameterReportDto[];
}

/** A named set of parameters for the report. */
export interface ParameterSetDto {
  /** Stable id of the set; empty for a new one. */
  id: string;
  /** Name the user gave the set. */
  name: string;
  /** The parameters, in report order. */
  parameters: ParameterRefDto[];
  /** When the set was last saved (UTC, ISO 8601). */
  updated: string;
  /** CreationGUID of the Revit project the set belongs to; absent = available in all projects. */
  projectId?: string;
  /** Title of that project when the set was saved — for display only. */
  projectName?: string;
}

/** The saved sets. */
export interface ParameterSetsResult {
  /** The file the sets live in. */
  path: string;
  /** All saved sets. */
  sets: ParameterSetDto[];
  /** Why the file could not be read, if it could not. */
  error?: string;
}

/** What a `.pat` file holds. */
export interface PatContent {
  /** The unit by `;%UNITS`; `null` when the file does not say it. */
  millimetersPerUnit: number | null;
  /** The patterns that could be read. */
  patterns: PatPattern[];
  /** What could not be read, with the line. */
  problems: string[];
}

/** A pattern of a `.pat` file. */
export interface PatPattern {
  /** Its name. */
  name: string;
  /** The text after the name. */
  description: string | null;
  /** `true` for `;%TYPE=MODEL`. */
  isModel: boolean;
  /** Its lines, in the unit of the file. */
  grids: HatchGrid[];
}

/** Input of `PinExtensionVersion`. */
export interface PinExtensionVersionRequest {
  /** The id of the extension. */
  id: string;
  /** The version to run (full or short id); null to run the current files again. */
  version?: string | null;
}

/** What the organization allows, for the pages: a switch that is off by a rule shows «Managed by your organization». */
export interface PolicyInfo {
  /** AI clients may connect. */
  aiClients: boolean;
  /** AI clients may run any C#. */
  executeCode: boolean;
  /** AI clients may use the pages of the user's buttons. */
  aiPages: boolean;
  /** The user may have buttons of their own. */
  ownButtons: boolean;
  /** Buttons may come from GitHub. */
  gitHubButtons: boolean;
  /** The only authors or repositories they may come from; empty for any. */
  gitHubAuthors: string[];
  /** AnalyseTool may look for a newer version. */
  updateCheck: boolean;
}

/** Input of `PreviewGitHubSource`. */
export interface PreviewGitHubSourceRequest {
  /** The address of a public repository, of a branch or of a folder of it. */
  link: string;
}

/** A parameter the open project has: bound to categories, or only carried by families. */
export interface ProjectParameterDto {
  /** The `ParameterElement` id. */
  id: number;
  /** The GUID of a shared parameter; absent for a project parameter. */
  guid?: string;
  /** The parameter name. */
  name: string;
  /** Shared (has a GUID) or project parameter. */
  isShared: boolean;
  /** Bound to categories; false — only loaded families carry it. */
  bound: boolean;
  /** Instance binding (true) or type binding (false); false when not bound. */
  isInstance: boolean;
  /** The data type, as Revit labels it. */
  dataType: string;
  /** The properties-palette group, as Revit labels it. */
  group: string;
  /** The names of the categories the parameter is bound to. */
  categories: string[];
}

/** The shared and project parameters of the open document. */
export interface ProjectParametersResult {
  /** The parameters by name. */
  parameters: ProjectParameterDto[];
}

/** The input of `ReadPatFile`. */
export interface ReadPatFileRequest {
  /** The full path of the .pat file. */
  path: string;
}

/** Input of `ReloadExtensions`. */
export interface ReloadExtensionsRequest {
  /** The id of one extension; reloads every extension when absent. */
  id?: string | null;
}

/** The result of `RemoveExtension`. */
export interface RemoveExtensionResult {
  /** Where the folder went, with its history. */
  movedTo: string;
}

/** The input of `RenderView`. */
export interface RenderViewRequest {
  /** The width of the picture in pixels; 1280 when omitted. */
  width?: number | null;
}

/** Filled against total for one category or level. */
export interface ReportCountDto {
  /** The category or level name. */
  name: string;
  /** Elements that carry the parameter. */
  total: number;
  /** Of those, how many have a value. */
  filled: number;
}

/** A value and how often it occurs. */
export interface ReportValueDto {
  /** The value as Revit displays it. */
  value: string;
  /** How many elements have it. */
  count: number;
}

/** Input of `ResetButtonStatistics`. */
export interface ResetButtonStatisticsRequest {
  /** The extension whose counts to forget; every button when absent. */
  extension?: string | null;
}

/** How many buttons were forgotten. */
export interface ResetButtonStatisticsResult {
  /** The buttons whose counts are gone. */
  removed: number;
}

/** The result of `ResetModelTestStatistics`. */
export interface ResetModelTestStatisticsResult {
  /** How many tests were forgotten. */
  removed: number;
}

/** Input of `RestoreExtensionVersion`. */
export interface RestoreExtensionVersionRequest {
  /** The id of the extension. */
  id: string;
  /** The version to bring back (full or short id). */
  version: string;
  /** Only this file, relative to the folder; the whole extension when absent. */
  file?: string | null;
}

/** A category or a parameter: as this Revit names it, and its API name. */
export interface RevitName {
  /** As Revit shows it, in its language: `Wände`, `Kennzeichen`. */
  name: string;
  /** The API name: `OST_Walls`, `ALL_MODEL_MARK`; for a parameter looked up by name, the name. */
  api: string;
}

/** The colour theme of Revit. */
export interface RevitTheme {
  /** `light` or `dark`. */
  theme: "light" | "dark";
}

/** Input of `RunButton`. */
export interface RunButtonRequest {
  /** The key of the button: <extension>/<name>. */
  key: string;
  /** The input of its command, from the form of the pane. */
  input?: unknown;
}

/** Input of `RunModelTests`. */
export interface RunModelTestsRequest {
  /** Only this suite (its id) or the suites of this extension (its id). */
  suite?: string | null;
  /** Only these tests, by full id. */
  tests?: string[] | null;
  /** Only tests with this trait, 'name=value' or 'name'. */
  trait?: string | null;
  /** Only these elements (ids): tests of the whole model do not run. */
  elementIds?: number[] | null;
  /** false skips the tests marked slow, for a quick check; every test runs by default, as Run on the page does. */
  includeSlow?: boolean;
  /** At most this many failing cases per test in the result; 200 by default. */
  maxCases?: number;
  /** Who runs it, shown on the page: page, watch, mcp. Defaults to where the call comes from. */
  trigger?: string | null;
}

/** Input of `SaveExtensionVersion`. */
export interface SaveExtensionVersionRequest {
  /** The id of the extension. */
  id: string;
  /** What changed, in a sentence. */
  message?: string | null;
}

/** The result of `SaveExtensionVersion`. */
export interface SaveExtensionVersionResult {
  /** The new version; `null` when nothing changed. */
  version: ExtensionVersion | null;
}

/** Input of `SavePaneProfile`. */
export interface SavePaneProfileRequest {
  /** The whole profile, as the pane keeps it. */
  profile: unknown;
}

/** The input of `SaveParameterSets`. */
export interface SaveParameterSetsRequest {
  /** All sets to keep; a set left out is deleted. */
  sets?: ParameterSetDto[] | null;
}

/** The input of `SaveSharedParameterFile`. */
export interface SaveSharedParameterFileRequest {
  /** Full path of the file to write. */
  path: string;
  /** The stamp GetSharedParameterFile returned; the save is refused if the file changed since. Omit to overwrite regardless. */
  stamp?: string | null;
  /** All groups of the file. */
  groups?: SharedParameterGroupDto[] | null;
  /** All parameters of the file. */
  parameters?: SharedParameterDto[] | null;
}

/** The input of `SelectElements`. */
export interface SelectElementsRequest {
  /** The element ids (`Value`); empty clears the selection. */
  ids: number[];
  /** Whether to zoom the active view to the selected elements. */
  zoom?: boolean;
}

/** The result of `SelectElements`. */
export interface SelectElementsResult {
  /** How many elements are selected now. */
  selected: number;
  /** The ids that are not in the document. */
  missing: number[];
}

/** The result of `GetSelectedLines`. */
export interface SelectedLines {
  /** The lines, millimetres in the model, from their lower left corner; a curve comes in short pieces. */
  lines: HatchLine[];
  /** How many selected elements are no lines. */
  ignored: number;
  /** The scale of the view (50 for 1:50): a drafting pattern of the same look is that much smaller. */
  viewScale: number;
}

/** The input of `SelectionInRevit`. */
export interface SelectionInRevitRequest {
  /** Element ids (Revit ElementId values) to select in the active document; empty clears the selection. */
  elementIds?: number[] | null;
}

/** The outcome of setting the selection. `Selected` is read back from Revit: ids the document does not hold never make it into the selection. */
export interface SelectionResult {
  /** Whether the selection was set. */
  ok: boolean;
  /** How many elements Revit holds selected now. */
  selected: number;
  /** Why the selection was not set, if so. */
  error: string | null;
  /** The requested ids that are not in the document; absent when all were found. */
  ignoredIds?: number[];
}

/** The result of `GetSelection`. */
export interface SelectionSummary {
  /** How many elements are selected. */
  count: number;
  /** The selected elements, or the first `Limit` of them. */
  elements: ElementSummary[];
}

/** Input of `SetAiPagesEnabled`. */
export interface SetAiPagesEnabledRequest {
  /** Whether AI clients may open and operate the pages of the user's buttons. */
  enabled: boolean;
}

/** How `ParameterWriteService` treats a parameter that already has a value. */
export type SetDataMode = "Overwrite" | "OnlyIfEmpty" | "SkipIfEqual";

/** The outcome of a bulk parameter write. `Skipped` counts the items whose element or parameter was not found, was read-only, could not take the value, or that the mode filtered out. */
export interface SetDataResult {
  /** Whether the transaction was committed. */
  ok: boolean;
  /** How many values were written. */
  written: number;
  /** How many items were not written. */
  skipped: number;
  /** Why nothing was written, if so. */
  error: string | null;
  /** Revit warnings the transaction resolved. */
  warnings: TransactionWarning[];
  /** The items that failed, with the reason; absent when none failed. */
  problems?: WriteProblem[];
}

/** The input of `SetDataToParameters`. */
export interface SetDataToParametersRequest {
  /** Parameter writes to apply. */
  items: (SetParamItem | null)[];
  /** How to apply: Overwrite (always), OnlyIfEmpty (skip if the parameter has a value), or SkipIfEqual. */
  mode?: SetDataMode;
}

/** Input of `SetExtensionEnabled`. */
export interface SetExtensionEnabledRequest {
  /** The id of the extension. */
  id: string;
  /** true to load it, false to keep it listed but unloaded. */
  enabled: boolean;
}

/** Input of `SetExtensionPanel`. */
export interface SetExtensionPanelRequest {
  /** The id of the folder (extension). */
  id: string;
  /** The panel to rename; absent to add a new panel. */
  panel?: string | null;
  /** The (new) name of the panel. */
  name: string;
}

/** Input of `SetMcpEnabled`. */
export interface SetMcpEnabledRequest {
  /** Whether AI clients may connect. */
  enabled: boolean;
}

/** One parameter write of `SetDataToParametersRequest`. */
export interface SetParamItem {
  /** Revit ElementId of the element to modify. */
  elementId: number;
  /** Parameter id: a BuiltInParameter integer value, or a ParameterElement ElementId for shared/project params. */
  id: number;
  /** New value as a string (parsed according to the parameter's storage type). */
  value?: string | null;
}

/** Input of `SetScriptingEnabled`. */
export interface SetScriptingEnabledRequest {
  /** Whether AI clients and pages may run any C# (ExecuteCode). */
  enabled: boolean;
}

/** The input of `SetSharedParameterFile`. */
export interface SetSharedParameterFileRequest {
  /** The shared parameter file. */
  path: string;
  /** Create the file, empty, when it does not exist. */
  create?: boolean;
}

/** A folder a repository brings: a tab, a folder of model tests, or an extension of `plugin.json`. */
export interface SharedFolder {
  /** The name of the tab or of the extension. */
  name: string;
  /** Its buttons. */
  buttons: string[];
  /** It holds model tests. */
  tests: boolean;
}

/** A parameter definition of the shared parameter file. */
export interface SharedParameterDto {
  /** Parameter GUID — its identity; never changes once created. */
  guid: string;
  /** Parameter name. */
  name: string;
  /** Data type as the file spells it: TEXT, INTEGER, NUMBER, LENGTH, AREA, VOLUME, ANGLE, YESNO, URL, MATERIAL… */
  dataType: string;
  /** For FAMILYTYPE parameters the category id; empty otherwise. */
  dataCategory: string;
  /** Id of the group the parameter belongs to. */
  groupId: number;
  /** Whether the parameter is visible in Revit. */
  visible: boolean;
  /** Tooltip text. */
  description: string;
  /** Whether users may edit the value. */
  userModifiable: boolean;
  /** Whether Revit hides the parameter when it has no value. */
  hideWhenNoValue: boolean;
}

/** The shared parameter file as the editor sees it. */
export interface SharedParameterFileData {
  /** Full path of the file; null when Revit has no shared parameter file set. */
  path: string | null;
  /** Whether the file exists on disk. */
  exists: boolean;
  /** Whether this is the file Revit currently uses (Manage → Shared Parameters). */
  isRevitCurrent: boolean;
  /** Version fingerprint of the file; pass it back to SaveSharedParameterFile. */
  stamp: string;
  /** Parameter groups of the file. */
  groups: SharedParameterGroupDto[];
  /** Parameter definitions of the file. */
  parameters: SharedParameterDto[];
  /** Why the file could not be read, if it could not. */
  error?: string;
}

/** A group of the shared parameter file. */
export interface SharedParameterGroupDto {
  /** Group number, unique in the file. */
  id: number;
  /** Group name. */
  name: string;
}

/** A sheet. */
export interface SheetInfo {
  /** The sheet id. */
  id: number;
  /** The sheet number. */
  number: string;
  /** The sheet name. */
  name: string;
}

/** The input of `ShowElementsIn3D`. */
export interface ShowElementsIn3DRequest {
  /** Element ids (Revit ElementId values) to isolate in the active view. */
  elementIds?: number[] | null;
  /** Instead of isolating, cut the 3D view with a section box around the elements (Revit's Selection Box). */
  sectionBox?: boolean;
}

/** The input of `ShowGeometry`. Coordinates are `[x, y, z]` in feet. */
export interface ShowGeometryRequest {
  /** Elements to draw with their geometry (`Value`). */
  ids?: number[] | null;
  /** Boxes by their corners. */
  boxes?: GeometryBox[] | null;
  /** Line segments. */
  lines?: GeometryLine[] | null;
  /** Points, drawn as small crosses. */
  points?: number[][] | null;
  /** The colour, `#RRGGBB`. */
  color?: string | null;
  /** The transparency of faces, 0 (opaque) to 100. */
  transparency?: number;
}

/** The result of `ShowGeometry`. */
export interface ShowGeometryResult {
  /** How many geometries this call added: 1, or 0 when there was nothing to draw. */
  added: number;
  /** The ids that are not in the document or have no geometry. */
  missing: number[];
  /** How many geometries are shown now, from every call. */
  shown: number;
  /** Why the active view does not show it (the Realistic display style); absent when it does. */
  hidden?: string;
}

/** The outcome of showing elements in a 3D view. */
export interface ShowIn3DResult {
  /** Whether the 3D view shows the elements now. */
  ok: boolean;
  /** How many elements it shows. */
  isolated: number;
  /** The name of the 3D view. */
  view: string | null;
  /** Why not, if so. */
  error: string | null;
}

/** One Revit warning that a write transaction resolved on its own. */
export interface TransactionWarning {
  /** Revit's own description text, as the user would have read it in the dialog. */
  description: string;
  /** The elements Revit blamed; empty when the warning is document-wide. */
  elementIds: number[];
}

/** The parameters of one type. */
export interface TypeParametersInfo {
  /** The type id. */
  typeId: number;
  /** All its parameters, empty ones included, by name. */
  parameters: FamilyParameterInfo[];
}

/** The parameters of a batch of types. */
export interface TypeParametersResult {
  /** One entry per type found; unknown ids are skipped. */
  types: TypeParametersInfo[];
}

/** Input of `UpdateExtensionButton`. */
export interface UpdateExtensionButtonRequest {
  /** The id of the folder (extension). */
  id: string;
  /** The current text of the button. */
  button: string;
  /** Its new text. */
  name: string;
  /** Its tooltip: what it does. */
  tooltip?: string | null;
  /** A plugin.json folder only: its own ribbon tab, empty for the folder's, absent to keep it. A button of a tab moves with MoveExtensionButton. */
  tab?: string | null;
  /** A plugin.json folder only: its own ribbon panel. A button of a tab moves with MoveExtensionButton. */
  panel?: string | null;
  /** Its page opens inside the pane (a small interface) instead of a window; absent to keep it. */
  dockable?: boolean | null;
}

/** Input of `UpdateExtensionFolder`. */
export interface UpdateExtensionFolderRequest {
  /** The id of the folder (extension). */
  id: string;
  /** Its new name. */
  name: string;
  /** What its buttons are for. */
  description?: string | null;
  /** The ribbon tab of its buttons: empty for the AnalyseTool tab, absent to keep it. */
  tab?: string | null;
  /** The ribbon panel of its buttons: empty for «Extensions», absent to keep it. */
  panel?: string | null;
}

/** Whether a newer AnalyseTool is released. */
export interface UpdateInfo {
  /** The installed version. */
  current: string;
  /** The latest release, when known. */
  latest: string | null;
  /** Its page on GitHub, with the installers. */
  url: string | null;
  /** Whether `Latest` is newer than `Current`. */
  available: boolean;
  /** When GitHub was asked last. */
  checkedAt: string | null;
}

/** A view of the project browser. */
export interface ViewInfo {
  /** The view id. */
  id: number;
  /** The view name. */
  name: string;
  /** The `ViewType` name. */
  viewType: string;
  /** Whether a viewport places it on a sheet. */
  isOnSheet: boolean;
}

/** The views and sheets of a document. */
export interface ViewsAndSheetsResult {
  /** The views: no templates, sheets or browser pseudo-views. */
  views: ViewInfo[];
  /** The sheets. */
  sheets: SheetInfo[];
}

/** A review warning of `GetWarningsInRevit`. */
export interface WarningInRevitModel {
  /** Revit's description text. */
  warningDescription: string;
  /** The ids of the failing elements. */
  failingElements: number[];
  /** The ids of the additional elements. */
  additionalElements: number[];
}

/** A user workset. */
export interface WorksetInfo {
  /** The workset id. */
  id: number;
  /** The workset name. */
  name: string;
  /** Whether it is open. */
  isOpen: boolean;
  /** Whether the current user owns it. */
  isEditable: boolean;
  /** The user who owns it; empty when nobody does. */
  owner: string;
}

/** The user worksets of a document. */
export interface WorksetsResult {
  /** Whether the document is workshared. */
  isWorkshared: boolean;
  /** The user worksets by name; empty for a non-workshared document. */
  worksets: WorksetInfo[];
}

/** Input of `WriteExtensionFile`. */
export interface WriteExtensionFileRequest {
  /** The id of the extension. */
  id: string;
  /** The file, relative to the extension folder, e.g. src/CountWalls.cs. Folders are created. */
  path: string;
  /** The whole new text of the file. */
  content: string;
}

/** One item of a parameter batch that was not written, and why. */
export interface WriteProblem {
  /** The element of the item. */
  elementId: number;
  /** The parameter of the item. */
  parameterId: number;
  /** Why it was not written. */
  reason: string;
}

/** Request and response of every command; `void` for a command without input. */
export interface Commands {
  AcceptModelTestFailures: { request: AcceptModelTestFailuresRequest; response: ModelTestBaselineResult };
  ActOnPage: { request: ActOnPageRequest; response: PageSnapshot };
  AddExtensionButton: { request: AddExtensionButtonRequest; response: ExtensionSummary };
  AddExtensionRoot: { request: ExtensionRootRequest; response: ExtensionRoots };
  AddGitHubSource: { request: AddGitHubSourceRequest; response: GitHubSource };
  BindSharedParameters: { request: BindSharedParametersRequest; response: BindResult };
  BrowseFile: { request: BrowseFileRequest; response: BrowseResult };
  BrowseFolder: { request: BrowseFolderRequest; response: BrowseResult };
  BuildExtension: { request: ExtensionRequest; response: BuildExtensionResult };
  CapturePage: { request: void; response: McpImage };
  ClearGeometry: { request: void; response: ClearGeometryResult };
  CountElementsByCategory: { request: void; response: CategoryCount[] };
  CreateExtension: { request: CreateExtensionRequest; response: ExtensionSummary };
  CreateExtensionFolder: { request: CreateExtensionFolderRequest; response: ExtensionSummary };
  CreateFillPattern: { request: CreateFillPatternRequest; response: CreateFillPatternResult };
  CreateModelTestSuite: { request: CreateModelTestSuiteRequest; response: ExtensionSummary };
  DeleteExtensionFile: { request: ExtensionFileRequest; response: ExtensionSummary | null };
  FixModelTestCases: { request: FixModelTestCasesRequest; response: ModelTestFixResult };
  GetActiveDocument: { request: void; response: DocumentSummary | null };
  GetAppInfo: { request: void; response: AppInfo };
  GetAuthoringGuide: { request: void; response: AuthoringGuide };
  GetBindingOptions: { request: void; response: BindingOptionsResult };
  GetButtonStatistics: { request: void; response: ButtonStatisticsResult };
  GetCadImports: { request: void; response: ImportInfo[] };
  GetCategoriesInRevit: { request: void; response: string[] };
  GetCategoryParameters: { request: GetCategoryParametersRequest; response: CategoryParametersResult };
  GetDataByCategoryName: { request: GetDataByCategoryNameRequest; response: DataElement[] };
  GetDocumentData: { request: void; response: DocumentData };
  GetElements: { request: GetElementsRequest; response: ElementsResult };
  GetExtensionDiff: { request: ExtensionDiffRequest; response: ExtensionFileDiff[] };
  GetExtensionRoots: { request: void; response: ExtensionRoots };
  GetExtensionVersions: { request: ExtensionVersionsRequest; response: ExtensionVersions };
  GetExtensions: { request: void; response: ExtensionList };
  GetFillPatterns: { request: void; response: FillPatternInfo[] };
  GetGitHubSources: { request: GetGitHubSourcesRequest; response: GitHubSource[] };
  GetLinksInRevit: { request: void; response: LinksResult };
  GetModelOverview: { request: void; response: ModelOverview };
  GetModelTestResults: { request: void; response: ModelTestRun | null };
  GetModelTestStatistics: { request: void; response: ModelTestStatisticsResult };
  GetModelTests: { request: void; response: ModelTestList };
  GetPaneButtons: { request: void; response: PaneOverview };
  GetPaneProfile: { request: void; response: PaneProfileResult };
  GetParameterReport: { request: GetParameterReportRequest; response: ParameterReportResult };
  GetParameterSets: { request: void; response: ParameterSetsResult };
  GetProjectParameters: { request: void; response: ProjectParametersResult };
  GetRevitTheme: { request: void; response: RevitTheme };
  GetSelectedLines: { request: void; response: SelectedLines };
  GetSelection: { request: GetSelectionRequest; response: SelectionSummary };
  GetSharedParameterFile: { request: GetSharedParameterFileRequest; response: SharedParameterFileData };
  GetTypeParameters: { request: GetTypeParametersRequest; response: TypeParametersResult };
  GetUpdate: { request: void; response: UpdateInfo };
  GetViewsAndSheets: { request: void; response: ViewsAndSheetsResult };
  GetWarningsInRevit: { request: void; response: WarningInRevitModel[] };
  GetWorksets: { request: void; response: WorksetsResult };
  InspectElement: { request: InspectElementRequest; response: InspectElementResult };
  InstallExtensionPackage: { request: InstallExtensionPackageRequest; response: PackageInstallResult };
  IsolationInRevit: { request: IsolationInRevitRequest; response: IsolationResult };
  ListExtensionFiles: { request: ExtensionRequest; response: ExtensionFile[] };
  MoveExtensionButton: { request: MoveExtensionButtonRequest; response: ExtensionSummary };
  OpenButtonPage: { request: OpenButtonPageRequest; response: PageSnapshot };
  OpenPath: { request: OpenPathRequest; response: null };
  OpenUrl: { request: OpenUrlRequest; response: null };
  OpenWindow: { request: OpenWindowRequest; response: null };
  PinExtensionVersion: { request: PinExtensionVersionRequest; response: ExtensionSummary | null };
  PreviewGitHubSource: { request: PreviewGitHubSourceRequest; response: GitHubPreview };
  ReadExtensionFile: { request: ExtensionFileRequest; response: ExtensionFileContent };
  ReadPage: { request: void; response: PageSnapshot };
  ReadPatFile: { request: ReadPatFileRequest; response: PatContent };
  RefreshButtons: { request: void; response: null };
  ReloadExtensions: { request: ReloadExtensionsRequest; response: ExtensionList };
  RemoveExtension: { request: ExtensionRequest; response: RemoveExtensionResult };
  RemoveExtensionRoot: { request: ExtensionRootRequest; response: ExtensionRoots };
  RemoveGitHubSource: { request: GitHubSourceRequest; response: GitHubSource[] };
  RenderView: { request: RenderViewRequest; response: McpImage };
  ResetButtonStatistics: { request: ResetButtonStatisticsRequest; response: ResetButtonStatisticsResult };
  ResetModelTestStatistics: { request: void; response: ResetModelTestStatisticsResult };
  RestoreExtensionVersion: { request: RestoreExtensionVersionRequest; response: SaveExtensionVersionResult };
  RunButton: { request: RunButtonRequest; response: ButtonRunResult };
  RunModelTests: { request: RunModelTestsRequest; response: ModelTestRun };
  SaveExtensionVersion: { request: SaveExtensionVersionRequest; response: SaveExtensionVersionResult };
  SavePaneProfile: { request: SavePaneProfileRequest; response: null };
  SaveParameterSets: { request: SaveParameterSetsRequest; response: ParameterSetsResult };
  SaveSharedParameterFile: { request: SaveSharedParameterFileRequest; response: SharedParameterFileData };
  SelectElements: { request: SelectElementsRequest; response: SelectElementsResult };
  SelectionInRevit: { request: SelectionInRevitRequest; response: SelectionResult };
  SetAiPagesEnabled: { request: SetAiPagesEnabledRequest; response: McpInfo };
  SetAuthoringRoot: { request: ExtensionRootRequest; response: ExtensionRoots };
  SetDataToParameters: { request: SetDataToParametersRequest; response: SetDataResult };
  SetExtensionEnabled: { request: SetExtensionEnabledRequest; response: ExtensionSummary | null };
  SetExtensionPanel: { request: SetExtensionPanelRequest; response: ExtensionSummary };
  SetMcpEnabled: { request: SetMcpEnabledRequest; response: McpInfo };
  SetScriptingEnabled: { request: SetScriptingEnabledRequest; response: McpInfo };
  SetSharedParameterFile: { request: SetSharedParameterFileRequest; response: SharedParameterFileData };
  ShowElementsIn3D: { request: ShowElementsIn3DRequest; response: ShowIn3DResult };
  ShowGeometry: { request: ShowGeometryRequest; response: ShowGeometryResult };
  UpdateExtensionButton: { request: UpdateExtensionButtonRequest; response: ExtensionSummary };
  UpdateExtensionFolder: { request: UpdateExtensionFolderRequest; response: ExtensionSummary };
  UpdateGitHubSource: { request: GitHubSourceRequest; response: GitHubSource };
  WriteExtensionFile: { request: WriteExtensionFileRequest; response: ExtensionSummary | null };
}

export type CommandName = keyof Commands;
