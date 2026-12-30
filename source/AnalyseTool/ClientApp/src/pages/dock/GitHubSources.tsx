import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { bridge } from "revit-bridge";
import { appCommands } from "../../api/app";
import { extensionCommands, type GitHubPreview, type GitHubSource, type SharedFolder } from "../../api/extensions";
import type { PaneFolder } from "../../api/pane";
import { ManagedNote, usePolicy } from "../../revit/policy";
import { messageOf, SHEET_FORM, useActions } from "./Actions";

/** The repositories whose buttons are installed. The host asks GitHub for updates at most once a day; the pane asks the host once an hour. */
export function useGitHubSources() {
  return useQuery({
    queryKey: ["githubSources"],
    queryFn: ({ signal }) => bridge.invoke<GitHubSource[]>(extensionCommands.GetGitHubSources, null, { signal }),
    staleTime: 60 * 60 * 1000,
    refetchInterval: 60 * 60 * 1000,
    retry: false,
  });
}

/** After a change of the repositories: the pane, the lists and the statistics read again — not the profile (the pane owns it). */
function useRefresh() {
  const client = useQueryClient();
  return () => void client.invalidateQueries({ predicate: (query) => query.queryKey[0] !== "paneProfile" });
}

/** Installs the latest version of a repository and says how it went. */
function useUpdateSource() {
  const actions = useActions();
  const refresh = useRefresh();
  return useMutation({
    mutationFn: (repository: string) => bridge.invoke<GitHubSource>(extensionCommands.UpdateGitHubSource, { repository }),
    onSuccess: (source) => {
      refresh();
      actions.toast(`${source.repository} is up to date${source.message ? ` — ${source.message}` : ""}`);
    },
    onError: (error) => actions.toast(messageOf(error), "error"),
  });
}

const ownerOf = (repository: string) => repository.split("/")[0];

/** Buttons from GitHub: the repositories of colleagues, their updates, and a new one by its link. */
export function GitHubSection() {
  const actions = useActions();
  const client = useQueryClient();
  const policy = usePolicy();
  const refresh = useRefresh();
  const sources = useGitHubSources();
  const update = useUpdateSource();
  const check = useMutation({
    mutationFn: () => bridge.invoke<GitHubSource[]>(extensionCommands.GetGitHubSources, { check: true }),
    onSuccess: (list) => {
      client.setQueryData(["githubSources"], list);
      const failed = list.find((source) => source.checkError);
      const count = list.filter((source) => source.updateAvailable).length;
      if (failed) actions.toast(failed.checkError!, "error");
      else actions.toast(count ? `${count} update${count > 1 ? "s" : ""} to install` : "Everything is up to date");
    },
    onError: (error) => actions.toast(messageOf(error), "error"),
  });
  const remove = useMutation({
    mutationFn: (repository: string) => bridge.invoke<GitHubSource[]>(extensionCommands.RemoveGitHubSource, { repository }),
    onSuccess: (_, repository) => {
      refresh();
      actions.toast(`Removed the buttons of ${repository}`);
    },
    onError: (error) => actions.toast(messageOf(error), "error"),
  });

  return (
    <section>
      <h2>From GitHub</h2>
      <p className="muted small">Buttons someone shares in a public repository. They run here, their author changes them, and a new version shows up as an update.</p>
      {sources.isPending && <p className="muted small">Loading…</p>}
      {sources.isError && <p className="error small">{messageOf(sources.error)}</p>}
      <ul className="dock-list package-list github-list">
        {sources.data?.map((source) => (
          <li key={source.repository}>
            <span className="dock-name">
              <button className="link-button" title="Open it on GitHub" onClick={() => void bridge.invoke(appCommands.OpenUrl, { url: source.url }).catch((error: unknown) => actions.toast(messageOf(error), "error"))}>
                {source.repository}
              </button>
              <span className="muted small">
                {[source.branch, source.path].filter(Boolean).map((part) => `${part} · `)}
                {source.folders.map((folder) => folder.name).join(", ") || "no buttons"}
              </span>
              {source.updateAvailable && <span className="update-text small">{source.latestMessage ? `New: ${source.latestMessage}` : "A new version is there"}</span>}
              {source.notes.map((note) => (
                <span key={note} className="muted small">
                  {note}
                </span>
              ))}
            </span>
            {source.updateAvailable && (
              <button className="update-button" disabled={update.isPending} onClick={() => update.mutate(source.repository)}>
                {update.isPending && update.variables === source.repository ? "Updating…" : "Update"}
              </button>
            )}
            <button
              className="icon-button"
              title="Remove"
              disabled={remove.isPending || update.isPending}
              onClick={() => {
                if (confirm(`Remove the buttons of ${source.repository}? They leave the pane and the ribbon; the folder moves to the AnalyseTool trash.`)) remove.mutate(source.repository);
              }}
            >
              ✕
            </button>
          </li>
        ))}
      </ul>
      {policy.gitHubButtons ? (
        <>
          <button onClick={() => actions.openSheet("Buttons from GitHub", <AddSourceForm />, "Look")}>Add from GitHub…</button>
          {policy.gitHubAuthors.length > 0 && <ManagedNote>Only from {policy.gitHubAuthors.join(", ")}.</ManagedNote>}
        </>
      ) : (
        <ManagedNote>Buttons from GitHub are turned off.</ManagedNote>
      )}
      {policy.gitHubButtons && !!sources.data?.length && (
        <button className="text-button" disabled={check.isPending} onClick={() => check.mutate()}>
          {check.isPending ? "Checking…" : "Check for updates"}
        </button>
      )}
    </section>
  );
}

/** The link; what it leads to is shown before anything is installed. */
function AddSourceForm() {
  const actions = useActions();
  const [link, setLink] = useState("");
  const look = useMutation({
    mutationFn: (value: string) => bridge.invoke<GitHubPreview>(extensionCommands.PreviewGitHubSource, { link: value }),
    onSuccess: (preview, value) =>
      preview.alreadyAdded
        ? actions.openSheet(preview.repository, <p className="muted">You have the buttons of {preview.repository} already.</p>)
        : actions.openSheet(preview.repository, <TrustSourceForm link={value} preview={preview} />, "Trust and add"),
  });

  return (
    <form
      id={SHEET_FORM}
      className="sheet-form"
      onSubmit={(event) => {
        event.preventDefault();
        if (link.trim() && !look.isPending) look.mutate(link.trim());
      }}
    >
      <label className="field">
        <span>Link to the repository</span>
        <input autoFocus value={link} onChange={(event) => setLink(event.target.value)} placeholder="https://github.com/owner/buttons" spellCheck={false} />
      </label>
      <p className="muted small">The address of a public repository, or of a branch or a folder in it. You see its buttons first; nothing is installed yet.</p>
      {look.isPending && <p className="muted small">Reading the repository…</p>}
      {look.isError && <p className="error small">{messageOf(look.error)}</p>}
    </form>
  );
}

/** What comes, and that it is code of someone else: adding is the consent to run it. */
function TrustSourceForm({ link, preview }: { link: string; preview: GitHubPreview }) {
  const actions = useActions();
  const refresh = useRefresh();
  const add = useMutation({
    mutationFn: () => bridge.invoke<GitHubSource>(extensionCommands.AddGitHubSource, { link, commit: preview.commit }),
    onSuccess: (source) => {
      refresh();
      actions.closeSheet();
      actions.toast(`Added ${source.folders.map((folder) => folder.name).join(", ")} from ${source.repository}`);
    },
  });

  return (
    <form
      id={SHEET_FORM}
      className="sheet-form"
      onSubmit={(event) => {
        event.preventDefault();
        if (!add.isPending) add.mutate();
      }}
    >
      <ul className="github-contents">
        {preview.folders.map((folder) => (
          <li key={folder.name}>
            <strong>{folder.name}</strong>
            <div className="muted small">{contents(folder)}</div>
          </li>
        ))}
      </ul>
      {preview.notes.map((note) => (
        <p key={note} className="muted small">
          {note}
        </p>
      ))}
      <div className="trust">
        <strong>Do you trust {ownerOf(preview.repository)}?</strong>
        <div className="small">These buttons are code that runs in your Revit and can do on this computer whatever you can. So can every update you install.</div>
      </div>
      <p className="muted small">
        Last change{preview.committedAt ? ` ${new Date(preview.committedAt).toLocaleDateString()}` : ""}: {preview.message || preview.commit.slice(0, 7)}
      </p>
      {add.isPending && <p className="muted small">Adding and compiling…</p>}
      {add.isError && <p className="error small">{messageOf(add.error)}</p>}
    </form>
  );
}

function contents(folder: SharedFolder) {
  if (folder.tests) return "Model tests";
  return folder.buttons.length ? folder.buttons.join(", ") : "No buttons";
}

/** In a folder whose buttons come from GitHub: whose they are, and its update. */
export function RepositoryNote({ folder }: { folder: PaneFolder }) {
  const sources = useGitHubSources();
  const update = useUpdateSource();
  if (!folder.repository) return null;
  const source = sources.data?.find((item) => item.repository.toLowerCase() === folder.repository!.toLowerCase());
  return (
    <>
      <p className="muted small">From GitHub, {folder.repository}: the buttons run here, their author changes them.</p>
      {source?.updateAvailable && (
        <button className="banner info" disabled={update.isPending} onClick={() => update.mutate(source.repository)}>
          A new version is there{source.latestMessage ? `: ${source.latestMessage}` : ""}. <b>{update.isPending ? "Updating…" : "Tap to update."}</b>
        </button>
      )}
    </>
  );
}
