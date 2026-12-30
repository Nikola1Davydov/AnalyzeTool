import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useContext, useEffect, useState } from "react";
import { bridge } from "revit-bridge";
import type { ExtensionSummary } from "../../api/extensions";
import {
  type CreateModelTestSuiteRequest,
  type ModelTestList,
  type ModelTestResult,
  type ModelTestRun,
  type ModelTestSuiteInfo,
  type ModelTestTemplate,
  bundledTestsId,
  modelTestCommands,
  modelTestsRanEvent,
  modelTestTemplates,
} from "../../api/modelTests";
import { appQueryKey, useAppQuery } from "../../revit/hooks";
import { appCommands } from "../../api/app";
import { usePolicy } from "../../revit/policy";
import { messageOf, SHEET_FORM, useActions } from "./Actions";
import { EditContext } from "./edit";
import { RunProgress, useRunProgress } from "../modelTests/RunProgress";
import { describeNew, newBySeverity, type NewBySeverity } from "../modelTests/severity";
import { Tile, TileIcon } from "./Tile";

/**
 * A folder of the Tests tab: an extension holding suites — a project, with as many suites as it likes. A read-only one is
 * someone else's to change: «AnalyseTool», the tests that come with it, or a folder from GitHub or the organization.
 */
export type TestFolder = { id: string; name: string; directory: string; suites: ModelTestSuiteInfo[]; readOnly: boolean };

/** The suites grouped by the folder (extension) they live in, in the order the host lists them. */
export function testFolders(list: ModelTestList | undefined): TestFolder[] {
  const folders = new Map<string, TestFolder>();
  for (const suite of list?.suites ?? []) {
    const folder = folders.get(suite.extensionId) ?? {
      id: suite.extensionId,
      name: suite.extensionName ?? suite.extensionId,
      directory: suite.directory,
      suites: [],
      readOnly: !!suite.readOnly,
    };
    folder.suites.push(suite);
    folders.set(suite.extensionId, folder);
  }

  return [...folders.values()];
}

/** Opens a folder of tests in Explorer — where an AI tool (Claude Code, Cursor) or an editor changes its C#. */
function openTestsFolder(directory: string, actions: ReturnType<typeof useActions>) {
  void bridge.invoke(appCommands.OpenPath, { path: directory }).catch((error: unknown) => actions.toast(messageOf(error), "error"));
}

/** The model tests of every folder, for the tiles. */
export function useTestFolders(enabled = true) {
  return useAppQuery<ModelTestList>(modelTestCommands.GetModelTests, null, { enabled });
}

/** The dot of a folder or a suite: red when something must be fixed, orange for warnings, none for infos. */
function badgeOf(fresh: NewBySeverity) {
  return fresh.Error ? "failing" : fresh.Warning ? "warning" : null;
}

/** The latest run, kept fresh: a run from an AI client or another window updates the badges here too. */
function useLatestRun() {
  const queryClient = useQueryClient();
  useEffect(() => bridge.on(modelTestsRanEvent, () => void queryClient.invalidateQueries({ queryKey: ["modelTestResults"] })), [queryClient]);
  return useQuery({
    queryKey: ["modelTestResults"],
    queryFn: ({ signal }) => bridge.invoke<ModelTestRun | null>(modelTestCommands.GetModelTestResults, null, { signal }),
  });
}

/**
 * The first screen of the Tests tab, laid out like the folders of Tools: a project is a folder, its suites are inside. A tile
 * shows a dot for the new failures of the latest run: red for errors, orange for warnings.
 */
export function TestsScreen({ onOpen, onGuide }: { onOpen: (id: string) => void; onGuide: () => void }) {
  const actions = useActions();
  const policy = usePolicy();
  const edit = useContext(EditContext);
  const tests = useTestFolders();
  const latest = useLatestRun();
  const results = new Map<string, ModelTestResult>((latest.data?.results ?? []).map((result) => [result.testId, result]));
  const folders = testFolders(tests.data);

  return (
    <>
      <h1 className="large-title">
        Tests
        {!bridge.inRevit && <span className="badge">mock</span>}
        <button className="help-button" title="How tests work" onClick={onGuide}>
          ?
        </button>
      </h1>
      {tests.isError && <p className="error small">{messageOf(tests.error)}</p>}
      <div className="grid">
        {folders.map((folder) => {
          const own = folder.suites.flatMap((suite) => suite.tests);
          const fresh = newBySeverity(own, (id) => results.get(id));
          const news = describeNew(fresh);
          const count = own.length;
          return (
            <Tile
              key={folder.id}
              label={folder.name}
              title={`${folder.name}${folder.id === bundledTestsId ? " — installed with AnalyseTool" : ""}\n${folder.suites.length} suite(s), ${count} test(s)${news ? `\n${news} in the latest run` : ""}`}
              icon={
                <span className="tile-icon folder-icon">
                  {folder.suites.slice(0, 4).map((suite) => (
                    <TileIcon key={suite.id} title={suite.name} />
                  ))}
                </span>
              }
              className="folder"
              badge={badgeOf(fresh)}
              editing={!folder.readOnly && edit.editing}
              onEdit={folder.readOnly ? undefined : edit.start}
              onOpenFolder={{
                title: folder.readOnly ? "Open the folder, to read: someone else changes these tests" : "Open the folder (edit the tests with an AI tool)",
                onClick: () => openTestsFolder(folder.directory, actions),
              }}
              onClick={() => onOpen(folder.id)}
            />
          );
        })}
        {policy.ownButtons && (
          <Tile
            label="New folder"
            className="add"
            title="A new folder of tests — a project — with its first suite and its own version history"
            icon={<span className="tile-icon add">+</span>}
            onClick={() => actions.openSheet("New folder of tests", <NewTestsForm onCreated={onOpen} />, "Create")}
          />
        )}
      </div>
      <p className="muted small center">
        A folder is a project: its suites are C# files that check the open model. Open one to run its tests, see what fails, repair it or accept it.
      </p>
    </>
  );
}

/**
 * A folder of tests, laid out like a folder of Tools: every suite a tile (a dot for its new failures), «New suite»
 * last. ▶ Run folder runs every suite of the folder; a tile opens the tests of its suite.
 */
export function TestFolderScreen({ folder, onOpen }: { folder: string; onOpen: (suite: string) => void }) {
  const actions = useActions();
  const policy = usePolicy();
  const edit = useContext(EditContext);
  const queryClient = useQueryClient();
  const tests = useTestFolders();
  const latest = useLatestRun();
  const [running, setRunning] = useState(false);
  const progress = useRunProgress();
  const found = testFolders(tests.data).find((item) => item.id === folder);
  const results = new Map<string, ModelTestResult>((latest.data?.results ?? []).map((result) => [result.testId, result]));

  async function runFolder() {
    setRunning(true);
    try {
      const run = await bridge.invoke<ModelTestRun>(modelTestCommands.RunModelTests, { suite: folder, includeSlow: true, trigger: "page" });
      queryClient.setQueryData(["modelTestResults"], run);
      const ranResults = new Map(run.results.map((result) => [result.testId, result]));
      const fresh = newBySeverity((found?.suites ?? []).flatMap((suite) => suite.tests), (id) => ranResults.get(id));
      const news = describeNew(fresh);
      // A run is red only for what must be fixed, or for a test that threw
      const parts = [`${run.totals.passed} of ${run.totals.tests} passed`, news, run.totals.errors ? `${run.totals.errors} test(s) threw` : ""];
      actions.toast(parts.filter(Boolean).join(" · "), fresh.Error || run.totals.errors ? "error" : "ok");
    } catch (failure) {
      actions.toast(messageOf(failure), "error");
    } finally {
      setRunning(false);
    }
  }

  if (!found) return <p className="muted small center">{tests.isPending ? "Loading…" : "This folder has no tests (any more)."}</p>;
  const folderTests = found.suites.flatMap((suite) => suite.tests);
  const ran = folderTests.map((test) => results.get(test.id)).filter((result): result is ModelTestResult => !!result);
  return (
    <>
      <div className="tests-folder-head">
        <button className="tests-run" disabled={running} onClick={() => void runFolder()}>
          {running ? "Running…" : "▶ Run folder"}
        </button>
        <span className="muted small">
          {ran.length
            ? `${ran.filter((result) => result.status === "passed").length} of ${ran.length} passed · ${describeNew(newBySeverity(folderTests, (id) => results.get(id))) || "nothing new failed"}`
            : `${found.suites.length} suite(s), ${found.suites.reduce((sum, suite) => sum + suite.tests.length, 0)} test(s)`}
        </span>
      </div>
      {progress && <RunProgress progress={progress} />}
      <div className="grid">
        {found.suites.map((suite) => {
          const own = suite.tests.map((test) => results.get(test.id)).filter((result): result is ModelTestResult => !!result);
          const fresh = newBySeverity(suite.tests, (id) => results.get(id));
          const news = describeNew(fresh);
          return (
            <Tile
              key={suite.id}
              label={suite.name}
              title={`${suite.name}\n${suite.tests.length} test(s)${own.length ? `\n${own.filter((result) => result.status === "passed").length} passed${news ? `, ${news}` : ""}` : ""}`}
              icon={<TileIcon title={suite.name} />}
              badge={badgeOf(fresh)}
              editing={edit.editing}
              onEdit={edit.start}
              onOpenFolder={{ title: "Open the folder of this suite", onClick: () => openTestsFolder(suite.directory, actions) }}
              onClick={() => onOpen(suite.id)}
            />
          );
        })}
        {!found.readOnly && policy.ownButtons && (
          <Tile
            label="New suite"
            className="add"
            title="One more suite in this folder: a C# file of example tests, or a ready suite — Model health, Naming"
            icon={<span className="tile-icon add">+</span>}
            onClick={() => actions.openSheet(`New suite in ${found.name}`, <NewTestsForm extension={folder} />, "Create")}
          />
        )}
      </div>
      {found.readOnly && (
        <p className="muted small center">
          {found.id === bundledTestsId ? "Installed with AnalyseTool and updated with it" : "Someone else changes this folder"}: run it and accept failures here.
          {policy.ownButtons && " To change a test, make a suite of your own — New folder › Start from."}
        </p>
      )}
    </>
  );
}

/** A new folder of tests, or one more suite in a folder. */
export function NewTestsForm({ extension, onCreated }: { extension?: string; onCreated?: (id: string) => void }) {
  const actions = useActions();
  const queryClient = useQueryClient();
  const [name, setName] = useState("");
  const [template, setTemplate] = useState<ModelTestTemplate>("Examples");
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const chosen = modelTestTemplates.find((candidate) => candidate.id === template) ?? modelTestTemplates[0];

  // A ready suite brings its name, until people type their own
  function choose(next: ModelTestTemplate) {
    if (!name.trim() || modelTestTemplates.some((candidate) => candidate.name === name.trim())) {
      setName(modelTestTemplates.find((candidate) => candidate.id === next)?.name ?? "");
    }
    setTemplate(next);
  }

  async function create() {
    if (!name.trim() || busy) return;
    setBusy(true);
    setError(null);
    try {
      const created = await bridge.invoke<ExtensionSummary>(modelTestCommands.CreateModelTestSuite, {
        name: name.trim(),
        extension,
        template,
      } satisfies CreateModelTestSuiteRequest);
      await queryClient.invalidateQueries({ queryKey: appQueryKey });
      actions.closeSheet();
      actions.toast(extension ? `Suite «${name.trim()}» added — it is a C# file to edit` : `Folder «${created.name}» with its first suite`);
      onCreated?.(created.id);
    } catch (failure) {
      setError(messageOf(failure));
    } finally {
      setBusy(false);
    }
  }

  return (
    <form
      id={SHEET_FORM}
      className="sheet-form"
      onSubmit={(event) => {
        event.preventDefault();
        void create();
      }}
    >
      <label className="field">
        <span>Start from</span>
        <select value={template} onChange={(event) => choose(event.target.value as ModelTestTemplate)}>
          {modelTestTemplates.map((candidate) => (
            <option key={candidate.id} value={candidate.id}>
              {candidate.label}
            </option>
          ))}
        </select>
      </label>
      <label className="field">
        <span>{extension ? "Suite" : "Folder — a project"}</span>
        <input autoFocus value={name} onChange={(event) => setName(event.target.value)} placeholder={extension ? "Sheets" : "BEP Project X"} />
      </label>
      <p className="muted small">
        {chosen.description}{" "}
        {extension
          ? "One more C# file in this folder."
          : "A folder with this suite as its first. Open it in your editor or let an AI client change it: every save loads the tests again."}
      </p>
      {busy && <p className="muted small">Creating…</p>}
      {error && <p className="error small">{error}</p>}
    </form>
  );
}
