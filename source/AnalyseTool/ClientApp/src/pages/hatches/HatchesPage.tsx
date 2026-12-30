import { Button, Dropdown, Field, Input, MessageBar, MessageBarBody, Option, Radio, RadioGroup, Tab, TabList, Text, ToggleButton, Tooltip } from "@fluentui/react-components";
import {
  Add20Regular,
  ArrowUndo20Regular,
  Circle20Regular,
  CursorClick20Regular,
  Delete20Regular,
  Edit20Regular,
  Eraser20Regular,
  FolderOpen20Regular,
  Line20Regular,
  Square20Regular,
  ZoomFit20Regular,
  ZoomIn20Regular,
  ZoomOut20Regular,
} from "@fluentui/react-icons";
import { useQueryClient } from "@tanstack/react-query";
import { type ReactNode, useCallback, useEffect, useMemo, useState } from "react";
import { browseFile } from "../../api/app";
import {
  type CreateFillPatternRequest,
  type CreateFillPatternResult,
  type FillPatternInfo,
  type HatchGrid,
  type HatchLine,
  type HatchOrientation,
  type PatContent,
  type SelectedLines,
  toolCommands,
} from "../../api/tools";
import { useConfirm } from "../../components/confirm";
import { useNotify } from "../../components/notify";
import { Page } from "../../components/Page";
import { useActiveDocument, useCommand, useInvoke } from "../../revit/hooks";
import { drawingToGrids, parseDashes, presets, scaleGrid, TOLERANCE, type Tile, tileOf } from "./hatch";
import { HatchCanvas, type Tool } from "./HatchCanvas";
import "./hatches.css";

type Source = "lines" | "draw" | "revit" | "pat";

const tools: { tool: Tool; label: string; icon: ReactNode }[] = [
  { tool: "line", label: "Line", icon: <Line20Regular /> },
  { tool: "rectangle", label: "Rectangle", icon: <Square20Regular /> },
  { tool: "circle", label: "Circle, from its centre", icon: <Circle20Regular /> },
  { tool: "pencil", label: "Freehand", icon: <Edit20Regular /> },
  { tool: "eraser", label: "Erase", icon: <Eraser20Regular /> },
];

/** Makes a fill pattern of Revit: from numbers, drawn by hand, from the lines selected in Revit or from a .pat file. */
export function HatchesPage() {
  const document = useActiveDocument();
  const patterns = useCommand<FillPatternInfo[]>(toolCommands.GetFillPatterns);
  const queryClient = useQueryClient();
  const invoke = useInvoke();
  const confirm = useConfirm();
  const notify = useNotify();

  const [source, setSource] = useState<Source>("lines");
  const [name, setName] = useState("");
  const [isModel, setIsModel] = useState(false);
  const [orientation, setOrientation] = useState<HatchOrientation>("View");
  const [zoom, setZoom] = useState(1);
  const [busy, setBusy] = useState(false);
  /** The hatch this page made last: its name stays in the field, and that is no conflict to warn of. */
  const [created, setCreated] = useState<number | null>(null);

  const [rows, setRows] = useState<HatchGrid[]>(presets[0].grids);

  // Every state of the drawing, so that undo goes back over everything: a line, an erased one, a cleared tile
  const [history, setHistory] = useState<HatchLine[][][]>([[]]);
  const [tile, setTile] = useState<Tile>({ width: 10, height: 10 });
  const [tool, setTool] = useState<Tool>("line");
  const [snap, setSnap] = useState(10);
  /** The scale of the view the drawing was taken from: between paper and building it is resized by it. */
  const [viewScale, setViewScale] = useState<number | null>(null);
  const shapes = history[history.length - 1];
  const setShapes = useCallback((next: (now: HatchLine[][]) => HatchLine[][]) => setHistory((all) => [...all, next(all[all.length - 1])]), []);
  const undo = useCallback(() => setHistory((all) => (all.length > 1 ? all.slice(0, -1) : all)), []);

  const [pat, setPat] = useState<{ file: string; content: PatContent } | null>(null);
  const [patIndex, setPatIndex] = useState(0);
  const [patUnit, setPatUnit] = useState(1);
  const [patScale, setPatScale] = useState(1);

  const drawn = useMemo(() => drawingToGrids(shapes.flat(), tile), [shapes, tile]);
  const patGrids = useMemo(
    () => (pat?.content.patterns[patIndex]?.grids ?? []).map((grid) => scaleGrid(grid, patUnit * patScale)),
    [pat, patIndex, patUnit, patScale],
  );
  const drawing = source === "draw" || source === "revit";
  const grids = source === "lines" ? rows : drawing ? drawn.grids : patGrids;

  // The whole pattern some times over
  const fit = drawing
    ? Math.max(tile.width, tile.height) * 3
    : Math.max(1, ...grids.map((grid) => Math.max(Math.abs(grid.offset), grid.segments.reduce((sum, value) => sum + value, 0)))) * 8;
  const zoomBy = useCallback((factor: number) => setZoom((now) => Math.min(20, Math.max(0.05, now * factor))), []);

  useEffect(() => {
    if (!drawing) return;
    const keys = (event: KeyboardEvent) => {
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "z" && !(event.target instanceof HTMLInputElement)) {
        event.preventDefault();
        undo();
      }
    };
    window.addEventListener("keydown", keys);
    return () => window.removeEventListener("keydown", keys);
  }, [drawing, undo]);

  function changeSource(next: Source) {
    setSource(next);
    setZoom(1);
  }

  /** A drawing taken from Revit keeps its look when it goes from paper to building or back. */
  function changeTarget(model: boolean) {
    if (model === isModel) return;
    setIsModel(model);
    if (viewScale === null) return;
    const factor = model ? viewScale : 1 / viewScale;
    setTile((now) => ({ width: now.width * factor, height: now.height * factor }));
    setHistory((all) => all.map((state) => state.map((shape) => shape.map((line) => scaleLine(line, factor)))));
  }

  async function takeSelection() {
    try {
      const selected = await invoke<SelectedLines>(toolCommands.GetSelectedLines);
      if (selected.lines.length === 0) {
        notify.warning("No lines are selected", "Select detail or model lines in Revit, then press the button again.");
        return;
      }
      const lines = selected.lines.map((line) => scaleLine(line, isModel ? 1 : 1 / selected.viewScale));
      setTile(tileOf(lines));
      setHistory([[], lines.map((line) => [line])]);
      setViewScale(selected.viewScale);
      setTool("line");
      changeSource("draw");
      if (selected.ignored > 0) notify.info(`${selected.ignored} selected elements are no lines and were left out`);
    } catch (error) {
      notify.failed(error, "Could not read the selection");
    }
  }

  function choosePattern(content: PatContent, index: number) {
    const pattern = content.patterns[index];
    setPatIndex(index);
    setZoom(1);
    if (!pattern) return;
    setName(pattern.name);
    // Not setIsModel: a drawing taken from Revit is resized with the kind
    changeTarget(pattern.isModel);
  }

  async function openPat() {
    try {
      const path = await browseFile({ title: "Hatch file", filter: "Hatch patterns|*.pat|All files|*.*" });
      if (!path) return;
      const content = await invoke<PatContent>(toolCommands.ReadPatFile, { path });
      setPat({ file: path.split(/[\\/]/).pop() ?? path, content });
      // A file that names no unit is one of AutoCAD, most often in inches
      setPatUnit(content.millimetersPerUnit ?? 25.4);
      setPatScale(1);
      choosePattern(content, 0);
    } catch (error) {
      notify.failed(error, "Could not read the file");
    }
  }

  const trimmed = name.trim();
  const existing = patterns.data?.find((item) => item.isModel === isModel && item.name.toLowerCase() === trimmed.toLowerCase());
  const canCreate = !!document.data && !!trimmed && grids.length > 0 && grids.every((grid) => grid.offset !== 0) && !busy;

  async function create() {
    if (!canCreate) return;
    if (
      existing &&
      !(await confirm({
        title: `Replace «${existing.name}»?`,
        message: "A fill pattern of this name is in the document. Everything that uses it gets the new lines.",
        confirmLabel: "Replace",
        danger: true,
      }))
    ) {
      return;
    }
    setBusy(true);
    try {
      const request: CreateFillPatternRequest = { name: trimmed, grids, isModel, orientation, overwrite: !!existing };
      const result = await invoke<CreateFillPatternResult>(toolCommands.CreateFillPattern, request);
      setCreated(result.pattern.id);
      notify.success(`«${result.pattern.name}» ${result.replaced ? "has the new lines" : "is in the document"}`, "Choose it in a filled region type or a material.");
      void queryClient.invalidateQueries({ queryKey: [document.data?.key ?? null, toolCommands.GetFillPatterns] });
    } catch (error) {
      notify.failed(error, "The hatch was not created");
    } finally {
      setBusy(false);
    }
  }

  const unitText = isModel ? "mm in the building" : "mm on paper";

  return (
    <Page title="Hatches" subtitle="Makes a fill pattern for filled regions and materials.">
      {document.isSuccess && !document.data && (
        <MessageBar intent="warning">
          <MessageBarBody>Open a project in Revit to create the hatch in it.</MessageBarBody>
        </MessageBar>
      )}
      <div className="hatch-layout">
        <div className="hatch-side">
          <TabList size="small" selectedValue={source} onTabSelect={(_, data) => changeSource(data.value as Source)}>
            <Tab value="lines">Lines</Tab>
            <Tab value="draw">Draw</Tab>
            <Tab value="revit">From Revit</Tab>
            <Tab value="pat">.pat file</Tab>
          </TabList>

          {source === "lines" && <LinesPanel rows={rows} onChange={setRows} onPreset={() => setZoom(1)} />}

          {source === "draw" && (
            <section className="panel hatch-panel">
              <Text className="muted small block-text">Draw in the preview: the blue tile repeats in every direction. A line may leave the tile, it comes in at the other side.</Text>
              <div className="hatch-fields">
                <NumberField label="Tile width" value={tile.width} min={0.01} onChange={(width) => setTile({ ...tile, width })} />
                <NumberField label="Tile height" value={tile.height} min={0.01} onChange={(height) => setTile({ ...tile, height })} />
                <Field label="Snap">
                  <Dropdown size="small" value={snap ? `1/${snap} of the tile` : "Off"} selectedOptions={[String(snap)]} onOptionSelect={(_, data) => setSnap(Number(data.optionValue))}>
                    {[0, 4, 8, 10, 12, 20].map((parts) => (
                      <Option key={parts} value={String(parts)}>
                        {parts ? `1/${parts} of the tile` : "Off"}
                      </Option>
                    ))}
                  </Dropdown>
                </Field>
              </div>
              {drawn.error > Math.min(tile.width, tile.height) * TOLERANCE && (
                <Text className="warning-text small block-text">
                  A line was turned by up to {format(drawn.error)} mm: in its own direction it would never repeat. Snap avoids this.
                </Text>
              )}
            </section>
          )}

          {source === "revit" && (
            <section className="panel hatch-panel">
              <Text className="block-text">Select in Revit the lines of one tile — detail or model lines, a group of them, a filled region — then press the button.</Text>
              <Button appearance="primary" icon={<CursorClick20Regular />} disabled={!document.data} onClick={() => void takeSelection()}>
                Take the selected lines
              </Button>
              <Text className="muted small block-text">They open under «Draw»: there you set the size of the tile and change the lines. A drafting hatch gets the size they have on paper in this view.</Text>
            </section>
          )}

          {source === "pat" && (
            <section className="panel hatch-panel">
              <Button icon={<FolderOpen20Regular />} onClick={() => void openPat()}>
                {pat ? pat.file : "Choose a .pat file"}
              </Button>
              {pat && pat.content.patterns.length > 0 && (
                <>
                  <Field label="Pattern">
                    <Dropdown
                      size="small"
                      value={pat.content.patterns[patIndex]?.name ?? ""}
                      selectedOptions={[String(patIndex)]}
                      onOptionSelect={(_, data) => choosePattern(pat.content, Number(data.optionValue))}
                    >
                      {pat.content.patterns.map((pattern, index) => (
                        <Option key={index} value={String(index)} text={pattern.name}>
                          {pattern.name}
                          {pattern.description && <span className="muted small"> {pattern.description}</span>}
                        </Option>
                      ))}
                    </Dropdown>
                  </Field>
                  <div className="hatch-fields">
                    <Field label="Unit of the file" hint={pat.content.millimetersPerUnit === null ? "The file does not say it." : undefined}>
                      <Dropdown size="small" value={patUnit === 1 ? "Millimetres" : "Inches"} selectedOptions={[String(patUnit)]} onOptionSelect={(_, data) => setPatUnit(Number(data.optionValue))}>
                        <Option value="1">Millimetres</Option>
                        <Option value="25.4">Inches</Option>
                      </Dropdown>
                    </Field>
                    <NumberField label="Scale" value={patScale} min={0.0001} onChange={setPatScale} />
                  </div>
                  <Button
                    size="small"
                    onClick={() => {
                      setRows(patGrids);
                      changeSource("lines");
                    }}
                  >
                    Change its lines
                  </Button>
                </>
              )}
              {pat && pat.content.problems.length > 0 && <Text className="warning-text small block-text hatch-problems">{pat.content.problems.slice(0, 5).join("\n")}</Text>}
            </section>
          )}

          <section className="panel hatch-panel">
            <Field
              label="Name"
              validationState={!existing ? "none" : existing.id === created ? "success" : "warning"}
              validationMessage={
                !existing ? undefined : existing.id === created ? "Created. For one more hatch, type another name." : "The document has a hatch of this name."
              }
            >
              <Input value={name} onChange={(_, data) => setName(data.value)} placeholder="Bricks 5 x 3" />
            </Field>
            <Field label="Kind">
              <RadioGroup value={isModel ? "model" : "drafting"} onChange={(_, data) => changeTarget(data.value === "model")}>
                <Radio value="drafting" label="Drafting — the same size on paper in every scale" />
                <Radio value="model" label="Model — real size in the building" />
              </RadioGroup>
            </Field>
            {!isModel && (
              <Field label="Direction">
                <Dropdown
                  size="small"
                  value={orientationText[orientation]}
                  selectedOptions={[orientation]}
                  onOptionSelect={(_, data) => setOrientation((data.optionValue ?? "View") as HatchOrientation)}
                >
                  {(Object.keys(orientationText) as HatchOrientation[]).map((key) => (
                    <Option key={key} value={key}>
                      {orientationText[key]}
                    </Option>
                  ))}
                </Dropdown>
              </Field>
            )}
            <Button appearance="primary" disabled={!canCreate} onClick={() => void create()}>
              {busy ? "Creating…" : existing ? "Replace in Revit" : "Create in Revit"}
            </Button>
          </section>
        </div>

        <div className="hatch-main">
          <div className="hatch-bar">
            {source === "draw" && (
              <>
                {tools.map((item) => (
                  <Tooltip key={item.tool} content={item.label} relationship="label">
                    <ToggleButton appearance="subtle" size="small" icon={<span className="hatch-icon">{item.icon}</span>} checked={tool === item.tool} onClick={() => setTool(item.tool)} />
                  </Tooltip>
                ))}
                <Tooltip content="Undo (Ctrl+Z)" relationship="label">
                  <Button appearance="subtle" size="small" icon={<ArrowUndo20Regular />} disabled={history.length < 2} onClick={undo} />
                </Tooltip>
                <Tooltip content="Clear the drawing" relationship="label">
                  <Button appearance="subtle" size="small" icon={<Delete20Regular />} disabled={shapes.length === 0} onClick={() => setShapes(() => [])} />
                </Tooltip>
              </>
            )}
            <span className="spacer" />
            <Text className="muted small">
              {format(fit * zoom)} {unitText}
            </Text>
            <Tooltip content="Zoom out" relationship="label">
              <Button appearance="subtle" size="small" icon={<ZoomOut20Regular />} onClick={() => zoomBy(1.4)} />
            </Tooltip>
            <Tooltip content="Zoom in" relationship="label">
              <Button appearance="subtle" size="small" icon={<ZoomIn20Regular />} onClick={() => zoomBy(1 / 1.4)} />
            </Tooltip>
            <Tooltip content="Show some repeats" relationship="label">
              <Button appearance="subtle" size="small" icon={<ZoomFit20Regular />} onClick={() => setZoom(1)} />
            </Tooltip>
          </div>
          <HatchCanvas
            grids={grids}
            width={fit * zoom}
            onZoom={zoomBy}
            drawing={
              source === "draw"
                ? {
                    tile,
                    shapes,
                    tool,
                    snap,
                    onAdd: (shape) => setShapes((now) => [...now, shape]),
                    onErase: (index) => setShapes((now) => now.filter((_, i) => i !== index)),
                  }
                : undefined
            }
          />
        </div>
      </div>
    </Page>
  );
}

const orientationText: Record<HatchOrientation, string> = {
  View: "Runs on through the whole view",
  Element: "Turns with the element",
  Readable: "Turns with the element, stays readable",
};

/** The pattern as numbers: one card per family of parallel lines. */
function LinesPanel({ rows, onChange, onPreset }: { rows: HatchGrid[]; onChange: (rows: HatchGrid[]) => void; onPreset: () => void }) {
  const change = (index: number, part: Partial<HatchGrid>) => onChange(rows.map((row, i) => (i === index ? { ...row, ...part } : row)));
  return (
    <section className="panel hatch-panel">
      <div className="hatch-presets">
        {presets.map((preset) => (
          <Button
            key={preset.name}
            size="small"
            onClick={() => {
              onChange(preset.grids);
              onPreset();
            }}
          >
            {preset.name}
          </Button>
        ))}
      </div>
      {rows.slice(0, 50).map((row, index) => (
        <div key={index} className="hatch-row">
          <div className="hatch-row-head">
            <Text weight="semibold">Lines {index + 1}</Text>
            <Button
              appearance="subtle"
              size="small"
              icon={<Delete20Regular />}
              aria-label={`Remove lines ${index + 1}`}
              disabled={rows.length === 1}
              onClick={() => onChange(rows.filter((_, i) => i !== index))}
            />
          </div>
          <div className="hatch-fields">
            <NumberField label="Angle, °" value={row.angle} onChange={(angle) => change(index, { angle })} />
            <NumberField label="Spacing, mm" value={row.offset} nonZero onChange={(offset) => change(index, { offset })} />
            <DashField value={row.segments} onChange={(segments) => change(index, { segments })} />
            <NumberField label="Dash shift" value={row.shift} disabled={row.segments.length === 0} onChange={(shift) => change(index, { shift })} />
            <NumberField label="Start X" value={row.originX} onChange={(originX) => change(index, { originX })} />
            <NumberField label="Start Y" value={row.originY} onChange={(originY) => change(index, { originY })} />
          </div>
        </div>
      ))}
      {rows.length > 50 && <Text className="muted small">…and {rows.length - 50} more, kept as they are.</Text>}
      <Button size="small" icon={<Add20Regular />} onClick={() => onChange([...rows, { ...rows[rows.length - 1], angle: (rows[rows.length - 1].angle + 90) % 180 }])}>
        Add lines
      </Button>
    </section>
  );
}

type NumberFieldProps = { label: string; value: number; min?: number; nonZero?: boolean; disabled?: boolean; onChange: (value: number) => void };

/** A number as the user types it, with a comma or a point; only a valid one is passed on. */
function NumberField({ label, value, min, nonZero, disabled, onChange }: NumberFieldProps) {
  const [text, setText] = useState(format(value));
  const parse = (typed: string) => (typed.trim() ? Number(typed.replace(",", ".")) : Number.NaN);
  const isValid = (number: number) => Number.isFinite(number) && (min === undefined || number >= min) && !(nonZero && number === 0);
  // The value changed elsewhere: a preset, a drawing taken from Revit
  useEffect(() => setText((now) => (Math.abs(parse(now) - value) < 1e-4 ? now : format(value))), [value]);
  return (
    <Field label={label} size="small" validationState={isValid(parse(text)) ? "none" : "error"}>
      <Input
        size="small"
        value={text}
        disabled={disabled}
        inputMode="decimal"
        onChange={(_, data) => {
          setText(data.value);
          const number = parse(data.value);
          if (isValid(number)) onChange(number);
        }}
        onBlur={() => setText(format(value))}
      />
    </Field>
  );
}

function DashField({ value, onChange }: { value: number[]; onChange: (value: number[]) => void }) {
  const joined = value.map(format).join(" ");
  const [text, setText] = useState(joined);
  useEffect(() => setText((now) => (parseDashes(now)?.map(format).join(" ") === joined ? now : joined)), [joined]);
  return (
    <Field label="Dash, gap …" size="small" validationState={parseDashes(text) ? "none" : "error"}>
      <Input
        size="small"
        value={text}
        placeholder="solid"
        onChange={(_, data) => {
          setText(data.value);
          const dashes = parseDashes(data.value);
          if (dashes) onChange(dashes);
        }}
        onBlur={() => setText(joined)}
      />
    </Field>
  );
}

const format = (value: number) => String(Math.round(value * 1e4) / 1e4);

const scaleLine = (line: HatchLine, factor: number): HatchLine => ({ x1: line.x1 * factor, y1: line.y1 * factor, x2: line.x2 * factor, y2: line.y2 * factor });
