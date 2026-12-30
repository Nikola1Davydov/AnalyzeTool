import { type PointerEvent, useEffect, useLayoutEffect, useMemo, useRef, useState } from "react";
import type { HatchGrid, HatchLine } from "../../api/wire.g";
import { type Box, circle, distanceTo, polyline, rectangle, simplify, type Stroke, strokesOf, type Tile } from "./hatch";

export type Tool = "line" | "rectangle" | "circle" | "pencil" | "eraser";

/** What the preview needs to be drawn on; without it, it only shows. */
export type Drawing = {
  tile: Tile;
  shapes: HatchLine[][];
  tool: Tool;
  /** The parts of a side of the tile a point snaps to; 0 for none. */
  snap: number;
  onAdd: (shape: HatchLine[]) => void;
  onErase: (index: number) => void;
};

type Props = {
  grids: HatchGrid[];
  /** The width of the view in millimetres. */
  width: number;
  drawing?: Drawing;
  onZoom?: (factor: number) => void;
};

/** The hatch as it will look, in any size; with `drawing` the user draws into it and sees every line repeat at once. */
export function HatchCanvas({ grids, width, drawing, onZoom }: Props) {
  const host = useRef<HTMLDivElement>(null);
  const [size, setSize] = useState({ width: 600, height: 400 });
  const [start, setStart] = useState<[number, number] | null>(null);
  const [points, setPoints] = useState<number[][]>([]);
  const [hover, setHover] = useState<[number, number] | null>(null);

  useLayoutEffect(() => {
    const element = host.current;
    if (!element) return;
    const measure = () => setSize({ width: Math.max(1, element.clientWidth), height: Math.max(1, element.clientHeight) });
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(element);
    return () => observer.disconnect();
  }, []);

  // React listens to the wheel passively, so the page would scroll along
  useEffect(() => {
    const element = host.current;
    if (!element || !onZoom) return;
    const zoom = (event: WheelEvent) => {
      event.preventDefault();
      onZoom(event.deltaY > 0 ? 1.15 : 1 / 1.15);
    };
    element.addEventListener("wheel", zoom, { passive: false });
    return () => element.removeEventListener("wheel", zoom);
  }, [onZoom]);

  useEffect(() => {
    const cancel = (event: KeyboardEvent) => {
      if (event.key === "Escape") setStart(null);
    };
    window.addEventListener("keydown", cancel);
    return () => window.removeEventListener("keydown", cancel);
  }, []);

  const tile = drawing?.tile;
  const unit = width / size.width;
  const box = useMemo<Box>(() => {
    const height = (width * size.height) / size.width;
    const [x, y] = tile ? [tile.width / 2, tile.height / 2] : [0, 0];
    return { left: x - width / 2, right: x + width / 2, bottom: y - height / 2, top: y + height / 2 };
  }, [width, size, tile]);
  const { strokes, complete } = useMemo(() => strokesOf(grids, box), [grids, box]);
  const path = useMemo(() => pathOf(strokes), [strokes]);

  const at = (event: PointerEvent): [number, number] => {
    const rect = host.current!.getBoundingClientRect();
    return [box.left + (event.clientX - rect.left) * unit, box.top - (event.clientY - rect.top) * unit];
  };
  const snapped = ([x, y]: [number, number]): [number, number] => {
    if (!drawing?.snap || drawing.tool === "pencil" || drawing.tool === "eraser") return [x, y];
    const [stepX, stepY] = [drawing.tile.width / drawing.snap, drawing.tile.height / drawing.snap];
    return [Math.round(x / stepX) * stepX, Math.round(y / stepY) * stepY];
  };

  /** The shape between the start and the pointer. */
  const shapeTo = ([x, y]: [number, number]): HatchLine[] => {
    if (!start || !drawing) return [];
    const [x1, y1] = start;
    switch (drawing.tool) {
      case "line":
        return [{ x1, y1, x2: x, y2: y }];
      case "rectangle":
        return rectangle(x1, y1, x, y);
      case "circle":
        return circle(x1, y1, Math.hypot(x - x1, y - y1));
      case "pencil":
        return polyline(simplify(points, 2 * unit));
      default:
        return [];
    }
  };

  /** The shape under the pointer: also under a repetition of it. */
  const hit = ([x, y]: [number, number]): number => {
    if (!drawing) return -1;
    const { width: w, height: h } = drawing.tile;
    let best = { index: -1, distance: 8 * unit };
    drawing.shapes.forEach((shape, index) => {
      for (const line of shape) {
        const i = Math.round((x - (line.x1 + line.x2) / 2) / w);
        const j = Math.round((y - (line.y1 + line.y2) / 2) / h);
        for (let di = -1; di <= 1; di++) {
          for (let dj = -1; dj <= 1; dj++) {
            const distance = distanceTo(line, x - (i + di) * w, y - (j + dj) * h);
            if (distance < best.distance) best = { index, distance };
          }
        }
      }
    });
    return best.index;
  };

  const down = (event: PointerEvent) => {
    if (!drawing || event.button !== 0) return;
    const point = snapped(at(event));
    if (drawing.tool === "eraser") {
      const index = hit(point);
      if (index >= 0) drawing.onErase(index);
      return;
    }
    host.current!.setPointerCapture(event.pointerId);
    setStart(point);
    setPoints([point]);
    setHover(point);
  };
  const move = (event: PointerEvent) => {
    if (!drawing) return;
    const point = snapped(at(event));
    setHover(point);
    if (start && drawing.tool === "pencil") setPoints((all) => [...all, point]);
  };
  const up = (event: PointerEvent) => {
    if (!drawing || !start) return;
    // Shorter than a few pixels was a click, not a line
    const shape = shapeTo(snapped(at(event))).filter((line) => Math.hypot(line.x2 - line.x1, line.y2 - line.y1) > 1e-6);
    const length = shape.reduce((sum, line) => sum + Math.hypot(line.x2 - line.x1, line.y2 - line.y1), 0);
    if (length > 3 * unit) drawing.onAdd(shape);
    setStart(null);
  };

  const erasing = drawing?.tool === "eraser" && hover ? hit(hover) : -1;
  const draft = start && hover ? shapeTo(hover) : [];

  return (
    <div
      ref={host}
      className={`hatch-canvas${drawing ? ` drawing ${drawing.tool}` : ""}`}
      onPointerDown={down}
      onPointerMove={move}
      onPointerUp={up}
      onPointerCancel={() => setStart(null)}
      onPointerLeave={() => setHover(null)}
    >
      <svg viewBox={`${box.left} ${-box.top} ${box.right - box.left} ${box.top - box.bottom}`} role="img" aria-label="Preview of the hatch">
        {/* Up is up, as in Revit */}
        <g transform="scale(1,-1)">
          {tile && <rect className="hatch-tile" width={tile.width} height={tile.height} />}
          <path className="hatch-stroke" d={path} />
          {drawing?.shapes.map((shape, index) => (
            <path key={index} className={index === erasing ? "hatch-drawn erasing" : "hatch-drawn"} d={pathOf(shape)} />
          ))}
          {draft.length > 0 && <path className="hatch-drawn" d={pathOf(draft)} />}
          {drawing && drawing.snap > 0 && tile && tile.width / drawing.snap > 5 * unit && tile.height / drawing.snap > 5 * unit && (
            <SnapDots tile={tile} parts={drawing.snap} unit={unit} />
          )}
          {drawing && hover && drawing.tool !== "eraser" && <circle className="hatch-cursor" cx={hover[0]} cy={hover[1]} r={4 * unit} />}
        </g>
      </svg>
      {!drawing && grids.length === 0 && <div className="hatch-empty">The hatch shows here.</div>}
      {!complete && <div className="hatch-note">Too dense to show here: zoom in, or make the distances larger.</div>}
    </div>
  );
}

function SnapDots({ tile, parts, unit }: { tile: Tile; parts: number; unit: number }) {
  const dots = [];
  for (let i = 0; i <= parts; i++) {
    for (let j = 0; j <= parts; j++) {
      dots.push(<circle key={`${i} ${j}`} cx={(i * tile.width) / parts} cy={(j * tile.height) / parts} r={unit} />);
    }
  }
  return <g className="hatch-dots">{dots}</g>;
}

function pathOf(strokes: Stroke[]) {
  return strokes.map((s) => `M${s.x1} ${s.y1}L${s.x2} ${s.y2}`).join("");
}
