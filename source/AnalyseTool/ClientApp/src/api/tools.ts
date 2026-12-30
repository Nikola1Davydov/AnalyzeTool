// The built-in commands ported from AnalyseTool 1.x (Features/Elements, Features/Actions, Features/SharedParameters).
// A property marked optional in a result is left out when it is null, as 1.x did.
//   const elements = useCommand<ElementsResult>(toolCommands.GetElements, request);
// The types come from the C# records: wire.g.ts is generated, see its first lines.

import type { CommandName, Commands } from "./wire.g";

export type {
  ActiveViewInfo,
  BindProblemDto,
  BindResult,
  BindSharedParametersRequest,
  BindableCategoryDto,
  BindingOptionsResult,
  CategoryInstanceCount,
  CategoryParameterInfo,
  CategoryParametersResult,
  DataElement,
  DocumentData,
  ElementItem,
  ElementsResult,
  FamilyParameterInfo,
  GetCategoryParametersRequest,
  GetDataByCategoryNameRequest,
  GetElementsRequest,
  GetParameterReportRequest,
  GetSharedParameterFileRequest,
  GetTypeParametersRequest,
  ImportInfo,
  IsolationInRevitRequest,
  IsolationResult,
  LevelInfo,
  LinkInfo,
  LinksResult,
  ModelOverview,
  ParameterData,
  ParameterGroupOptionDto,
  ParameterOrigin,
  ParameterRef,
  ParameterRefDto,
  ParameterReportDto,
  ParameterReportResult,
  ParameterSetDto,
  ParameterSetsResult,
  ProjectParameterDto,
  ProjectParametersResult,
  ReportCountDto,
  ReportValueDto,
  SaveParameterSetsRequest,
  SaveSharedParameterFileRequest,
  SelectionInRevitRequest,
  SelectionResult,
  SetDataMode,
  SetDataResult,
  SetDataToParametersRequest,
  SetParamItem,
  SetSharedParameterFileRequest,
  SharedParameterDto,
  SharedParameterFileData,
  SharedParameterGroupDto,
  SheetInfo,
  TransactionWarning,
  TypeParametersInfo,
  TypeParametersResult,
  ViewInfo,
  ViewsAndSheetsResult,
  WarningInRevitModel,
  WorksetInfo,
  WorksetsResult,
  WriteProblem,
} from "./wire.g";

/** Every ported command by name. */
export const toolCommands = {
  // Elements
  GetCadImports: "GetCadImports",
  GetCategoriesInRevit: "GetCategoriesInRevit",
  GetCategoryParameters: "GetCategoryParameters",
  GetDataByCategoryName: "GetDataByCategoryName",
  GetDocumentData: "GetDocumentData",
  GetElements: "GetElements",
  GetLinksInRevit: "GetLinksInRevit",
  GetModelOverview: "GetModelOverview",
  GetTypeParameters: "GetTypeParameters",
  GetViewsAndSheets: "GetViewsAndSheets",
  GetWarningsInRevit: "GetWarningsInRevit",
  GetWorksets: "GetWorksets",
  // Actions
  IsolationInRevit: "IsolationInRevit",
  SelectionInRevit: "SelectionInRevit",
  SetDataToParameters: "SetDataToParameters",
  // SharedParameters
  BindSharedParameters: "BindSharedParameters",
  GetBindingOptions: "GetBindingOptions",
  GetParameterReport: "GetParameterReport",
  GetParameterSets: "GetParameterSets",
  GetProjectParameters: "GetProjectParameters",
  GetSharedParameterFile: "GetSharedParameterFile",
  SaveParameterSets: "SaveParameterSets",
  SaveSharedParameterFile: "SaveSharedParameterFile",
  SetSharedParameterFile: "SetSharedParameterFile",
} as const satisfies Record<string, CommandName>;

export type ToolCommandName = keyof typeof toolCommands;

export type ToolRequest<TName extends ToolCommandName> = Commands[TName]["request"];
export type ToolResponse<TName extends ToolCommandName> = Commands[TName]["response"];
