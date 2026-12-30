import { useQuery } from "@tanstack/react-query";
import { bridge } from "revit-bridge";
import { type AppInfo, appCommands } from "../api/app";
import type { PolicyInfo } from "../api/wire.g";

// What the organization allows (OrganizationPolicy in C#). The pages only hide or lock what is forbidden:
// the commands refuse it themselves.

const everything: PolicyInfo = { aiClients: true, executeCode: true, aiPages: true, ownButtons: true, gitHubButtons: true, gitHubAuthors: [], updateCheck: true };

/** The rules of the organization; everything is allowed until they are read, and when there are none. */
export function usePolicy(): PolicyInfo {
  const info = useQuery({ queryKey: ["appInfo"], queryFn: ({ signal }) => bridge.invoke<AppInfo>(appCommands.GetAppInfo, null, { signal }) });
  return info.data?.policy ?? everything;
}

/** The line under a locked setting. */
export function ManagedNote({ children }: { children?: React.ReactNode }) {
  return <p className="muted small managed-note">🔒 Managed by your organization.{children ? <> {children}</> : null}</p>;
}
