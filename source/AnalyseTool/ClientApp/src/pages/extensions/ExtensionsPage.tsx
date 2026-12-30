import {
  Button,
  Link,
  Menu,
  MenuItem,
  MenuList,
  MenuPopover,
  MenuTrigger,
  MessageBar,
  MessageBarBody,
  MessageBarTitle,
  Spinner,
  Switch,
  Tooltip,
} from "@fluentui/react-components";
import {
  Add16Regular,
  ArrowClockwise16Regular,
  ArrowDownload16Regular,
  Delete16Regular,
  FolderOpen16Regular,
  MoreHorizontal16Regular,
  Open16Regular,
  Settings16Regular,
} from "@fluentui/react-icons";
import { type ExtensionList, type ExtensionSummary, extensionCommands, isReadOnly } from "../../api/extensions";
import { browseFile, openPath, openWindow } from "../../api/app";
import { plural } from "../../components/format";
import { errorText, useNotify } from "../../components/notify";
import { Empty, Page } from "../../components/Page";
import { useAppQuery } from "../../revit/hooks";
import { usePolicy } from "../../revit/policy";
import { href, navigate } from "../../router";
import { useExtensionActions, useInstallPackage } from "./actions";
import { DiagnosticsList, KindBadge, StatusBadges, VersionBadge } from "./parts";

/** The extension manager: every extension with its kind, state, problems and versions. */
export function ExtensionsPage() {
  const list = useAppQuery<ExtensionList>(extensionCommands.GetExtensions);
  const actions = useExtensionActions();
  const notify = useNotify();
  const install = useInstallPackage();
  const policy = usePolicy();
  const extensions = [...(list.data?.extensions ?? [])].sort(
    (a, b) => (a.zone === b.zone ? a.name.localeCompare(b.name) : a.zone === "Dev" ? -1 : 1),
  );
  const broken = Object.entries(list.data?.brokenFolders ?? {});

  return (
    <Page
      title="Extensions"
      subtitle={
        <>
          Your own ribbon buttons — C# commands and pages, each in a folder with its own history.
          {list.data && <> Loaded for Revit {list.data.revitVersion}.</>}
        </>
      }
      actions={
        <>
          <Button appearance="primary" icon={<Add16Regular />} disabled={!policy.ownButtons} onClick={() => navigate("/extensions/new")}>
            New button
          </Button>
          <Button
            icon={<ArrowDownload16Regular />}
            disabled={install.busy || !policy.ownButtons}
            onClick={async () => {
              try {
                const path = await browseFile({ title: "Install extension package", filter: "Extension package|*.zip" });
                if (path) await install.run(path);
              } catch (error) {
                notify.failed(error);
              }
            }}
          >
            Install package…
          </Button>
          <Button
            icon={<ArrowClockwise16Regular />}
            disabled={actions.reload.isPending}
            onClick={() => actions.reload.mutate({})}
          >
            Reload all
          </Button>
          <Tooltip content="Folders of extensions" relationship="label">
            <Button
              icon={<Settings16Regular />}
              appearance="subtle"
              onClick={() => openWindow("/settings").catch((error) => notify.failed(error))}
            />
          </Tooltip>
        </>
      }
    >
      {list.isPending && <Spinner label="Loading extensions…" />}
      {list.isError && (
        <MessageBar intent="error">
          <MessageBarBody>{errorText(list.error)}</MessageBarBody>
        </MessageBar>
      )}

      {broken.length > 0 && (
        <MessageBar intent="warning" layout="multiline" className="block">
          <MessageBarBody>
            <MessageBarTitle>{plural(broken.length, "folder")} could not be read</MessageBarTitle>
            <ul className="plain-list">
              {broken.map(([folder, reason]) => (
                <li key={folder}>
                  <Link onClick={() => openPath(folder).catch((error) => notify.failed(error))}>{folder}</Link> — {reason}
                </li>
              ))}
            </ul>
          </MessageBarBody>
        </MessageBar>
      )}

      {list.isSuccess && !extensions.length && (
        <Empty>
          {policy.ownButtons ? (
            <>
              No extensions yet. <Link href={href("/extensions/new")}>Create your first button</Link> — AnalyseTool writes the C#
              for you to edit, and keeps every saved version.
            </>
          ) : (
            "No extensions. Your organization turned off buttons of your own."
          )}
        </Empty>
      )}

      {extensions.length > 0 && (
        <div className="list-card">
          {extensions.map((extension) => (
            <ExtensionItem key={extension.id} extension={extension} actions={actions} />
          ))}
        </div>
      )}
    </Page>
  );
}

function ExtensionItem({
  extension,
  actions,
}: {
  extension: ExtensionSummary;
  actions: ReturnType<typeof useExtensionActions>;
}) {
  const notify = useNotify();
  const detail = `/extensions/${encodeURIComponent(extension.id)}`;
  const hasProblems = extension.errors.length > 0 || extension.diagnostics.length > 0;

  return (
    <div className={extension.enabled ? "list-item" : "list-item off"}>
      <div className="list-row">
        <div className="list-main">
          <Link href={href(detail)} className="list-title">
            {extension.name}
          </Link>
          <span className="muted small list-meta">
            <span className="mono">{extension.id}</span> · v{extension.version}
            {extension.publisher && <> · {extension.publisher}</>}
          </span>
          {extension.description && <span className="small">{extension.description}</span>}
          <span className="badges list-badges">
            <KindBadge extension={extension} />
            <StatusBadges extension={extension} />
            <VersionBadge extension={extension} />
          </span>
          {(extension.buttons.length > 0 || extension.commands.length > 0) && (
            <span className="muted small">
              {extension.buttons.length > 0 && <>Buttons: {extension.buttons.join(", ")}</>}
              {extension.buttons.length > 0 && extension.commands.length > 0 && " · "}
              {extension.commands.length > 0 && (
                <Tooltip content={extension.commands.join("\n")} relationship="description">
                  <span>{plural(extension.commands.length, "command")}</span>
                </Tooltip>
              )}
            </span>
          )}
        </div>
        <div className="list-trailing">
          <Switch
            checked={extension.enabled}
            disabled={actions.setEnabled.isPending}
            onChange={(_, data) => actions.setEnabled.mutate({ id: extension.id, enabled: data.checked })}
            aria-label={extension.enabled ? "Turn off" : "Turn on"}
          />
          <Menu>
            <MenuTrigger disableButtonEnhancement>
              <Button appearance="subtle" size="small" icon={<MoreHorizontal16Regular />} aria-label="More" />
            </MenuTrigger>
            <MenuPopover>
              <MenuList>
                <MenuItem icon={<Open16Regular />} onClick={() => navigate(detail)}>
                  {isReadOnly(extension) ? "Details and code" : "Details and versions"}
                </MenuItem>
                <MenuItem
                  icon={<FolderOpen16Regular />}
                  onClick={() => openPath(extension.directory).catch((error) => notify.failed(error))}
                >
                  Open folder
                </MenuItem>
                <MenuItem icon={<ArrowClockwise16Regular />} onClick={() => actions.reload.mutate({ id: extension.id })}>
                  Reload
                </MenuItem>
                {!isReadOnly(extension) && (
                  <MenuItem icon={<Delete16Regular />} onClick={() => void actions.remove(extension)}>
                    Remove…
                  </MenuItem>
                )}
              </MenuList>
            </MenuPopover>
          </Menu>
        </div>
      </div>
      {hasProblems && (
        <div className="list-detail problems">
          {extension.errors.map((error, index) => (
            <div key={index} className="error-text small">
              {error}
            </div>
          ))}
          <DiagnosticsList
            diagnostics={extension.diagnostics}
            max={3}
            onOpen={(diagnostic) => navigate(detail, { tab: "files", file: diagnostic.file, line: diagnostic.line })}
          />
        </div>
      )}
    </div>
  );
}
