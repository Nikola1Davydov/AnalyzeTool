// The geometry of the hatch editor, without React: a drawing on a repeating tile becomes the families of parallel lines
// Revit and .pat files know, and those become the strokes of the preview. Millimetres and degrees.

import type { HatchGrid, HatchLine } from "../../api/wire.g";

export type Tile = { width: number; height: number };
export type Stroke = { x1: number; y1: number; x2: number; y2: number };
export type Box = { left: number; bottom: number; right: number; top: number };

/** The most tiles a line may cross in one direction before it meets itself; more gives lines too close for Revit. */
const MAX_STEPS = 40;

/** How far the end of a line may move for a simpler direction, as a part of the tile: nobody sees it. */
export const TOLERANCE = 1 / 600;

const gcd = (a: number, b: number): number => (b === 0 ? Math.abs(a) : gcd(b, a % b));
const mod = (value: number, by: number) => ((value % by) + by) % by;
/** Into the tile; its far edge is the near edge of the next one, also when a sum ends a hair before it. */
const wrap = (value: number, by: number) => {
  const inside = Math.round(mod(value, by) * 1e4) / 1e4;
  return by - inside < 1e-3 * Math.min(1, by) ? 0 : inside;
};
const round = (value: number) => Math.round(value * 1e6) / 1e6 || 0;

/** Integers m, n with a·n − b·m = 1, for a and b without a common divisor. */
function neighbour(a: number, b: number): [number, number] {
  // Extended Euclid: x·a + y·b = ±1
  let [r0, r1, x0, x1, y0, y1] = [a, b, 1, 0, 0, 1];
  while (r1 !== 0) {
    const q = Math.trunc(r0 / r1);
    [r0, r1] = [r1, r0 - q * r1];
    [x0, x1] = [x1, x0 - q * x1];
    [y0, y1] = [y1, y0 - q * y1];
  }
  return [-y0 * r0, x0 * r0];
}

/**
 * The step (a tiles right, b tiles up) in which a line repeats itself. A line whose direction never meets the same point of
 * the tile again cannot be a hatch: it is turned a little, to the simplest direction whose end stays within `tolerance`.
 */
function stepOf(dx: number, dy: number, tile: Tile, tolerance: number): { a: number; b: number; error: number } {
  const length = Math.hypot(dx, dy);
  let best = { a: 1, b: 0, error: Infinity };
  for (let sum = 1; sum <= 2 * MAX_STEPS; sum++) {
    for (let a = Math.max(0, sum - MAX_STEPS); a <= Math.min(sum, MAX_STEPS); a++) {
      const b = sum - a;
      if (gcd(a, b) !== 1) continue;
      for (const up of b === 0 || a === 0 ? [b] : [b, -b]) {
        const vx = a * tile.width;
        const vy = up * tile.height;
        const error = Math.abs(dx * vy - dy * vx) / Math.hypot(vx, vy);
        if (error < best.error - 1e-9) best = { a, b: up, error };
      }
    }
    if (best.error <= tolerance) break;
  }
  return length === 0 ? { a: 1, b: 0, error: 0 } : best;
}

/** One line of the drawing as a family of parallel dashed lines that puts it into every tile. */
export function lineToGrid(line: HatchLine, tile: Tile): { grid: HatchGrid; error: number } {
  const dx = line.x2 - line.x1;
  const dy = line.y2 - line.y1;
  const { a, b, error } = stepOf(dx, dy, tile, Math.min(tile.width, tile.height) * TOLERANCE);
  const vx = a * tile.width;
  const vy = b * tile.height;
  const period = Math.hypot(vx, vy);
  // The start of the dash is the end the direction leads away from
  const forward = dx * vx + dy * vy >= 0;
  const [x, y] = forward ? [line.x1, line.y1] : [line.x2, line.y2];
  const length = Math.hypot(dx, dy);
  const [m, n] = neighbour(a, b);
  const shift = mod((m * tile.width * vx + n * tile.height * vy) / period, period);
  const solid = length >= period - 1e-6;
  return {
    grid: {
      angle: round((Math.atan2(vy, vx) * 180) / Math.PI),
      originX: round(x),
      originY: round(y),
      shift: round(shift),
      offset: round((tile.width * tile.height) / period),
      segments: solid ? [] : [round(length), round(period - length)],
    },
    error,
  };
}

/** The drawing as lines of a pattern; `error` is how far the end of a line had to move, at most. */
export function drawingToGrids(lines: HatchLine[], tile: Tile): { grids: HatchGrid[]; error: number } {
  const grids = new Map<string, HatchGrid>();
  let error = 0;
  for (const line of lines) {
    if (Math.hypot(line.x2 - line.x1, line.y2 - line.y1) < 1e-6) continue;
    const result = lineToGrid(line, tile);
    error = Math.max(error, result.error);
    // The same line drawn twice, or once more in the next tile, is one line
    const wrapped = { ...result.grid, originX: wrap(result.grid.originX, tile.width), originY: wrap(result.grid.originY, tile.height) };
    grids.set(JSON.stringify(wrapped), wrapped);
  }
  return { grids: [...grids.values()], error };
}

/** The strokes of a pattern inside a box. `limit` stops a pattern too dense to show; then `complete` is false. */
export function strokesOf(grids: HatchGrid[], box: Box, limit = 40_000): { strokes: Stroke[]; complete: boolean } {
  const strokes: Stroke[] = [];
  const corners = [
    [box.left, box.bottom],
    [box.right, box.bottom],
    [box.left, box.top],
    [box.right, box.top],
  ];
  for (const grid of grids) {
    if (!grid.offset || !Number.isFinite(grid.offset)) continue;
    const angle = (grid.angle * Math.PI) / 180;
    const [ux, uy] = [Math.cos(angle), Math.sin(angle)];
    const along = corners.map(([x, y]) => (x - grid.originX) * ux + (y - grid.originY) * uy);
    const across = corners.map(([x, y]) => (-(x - grid.originX) * uy + (y - grid.originY) * ux) / grid.offset);
    const [from, to] = [Math.min(...along), Math.max(...along)];
    const [first, last] = [Math.ceil(Math.min(...across) - 1e-9), Math.floor(Math.max(...across) + 1e-9)];
    const period = grid.segments.reduce((sum, value) => sum + value, 0);
    for (let index = first; index <= last; index++) {
      const px = grid.originX - uy * grid.offset * index;
      const py = grid.originY + ux * grid.offset * index;
      const add = (start: number, end: number) => {
        strokes.push({ x1: px + ux * start, y1: py + uy * start, x2: px + ux * end, y2: py + uy * end });
      };
      if (period <= 0) {
        add(from, to);
      } else {
        const start = grid.shift * index;
        for (let at = start + Math.floor((from - start) / period) * period; at < to; at += period) {
          let position = at;
          for (let part = 0; part < grid.segments.length; part += 2) {
            const end = position + grid.segments[part];
            if (end >= from && position <= to) add(position, end);
            position = end + (grid.segments[part + 1] ?? 0);
          }
          if (strokes.length > limit) return { strokes, complete: false };
        }
      }
      if (strokes.length > limit) return { strokes, complete: false };
    }
  }
  return { strokes, complete: true };
}

export const scaleGrid = (grid: HatchGrid, factor: number): HatchGrid => ({
  angle: grid.angle,
  originX: grid.originX * factor,
  originY: grid.originY * factor,
  shift: grid.shift * factor,
  offset: grid.offset * factor,
  segments: grid.segments.map((value) => value * factor),
});

/** The distance from a point to a line of the drawing: what the eraser hits. */
export function distanceTo(line: HatchLine, x: number, y: number): number {
  const dx = line.x2 - line.x1;
  const dy = line.y2 - line.y1;
  const square = dx * dx + dy * dy;
  const t = square === 0 ? 0 : Math.max(0, Math.min(1, ((x - line.x1) * dx + (y - line.y1) * dy) / square));
  return Math.hypot(x - line.x1 - t * dx, y - line.y1 - t * dy);
}

/**
 * «10, 5» — dashes and gaps as the user types them; null when it is no such list. A comma between two digits is a decimal
 * comma, as in the number fields: «2,5 1,5» is 2.5 and 1.5.
 */
export function parseDashes(text: string): number[] | null {
  const parts = text.split(/(?:[\s;]|,(?!\d)|(?<!\d),)+/).filter(Boolean);
  const values = parts.map((part) => Number(part.replace(",", ".")));
  if (values.some((value) => !Number.isFinite(value) || value < 0) || values.length % 2 === 1) return null;
  return values.length > 0 && values.every((value, index) => index % 2 === 0 || value === 0) ? null : values;
}

/** The usual patterns to begin with, for a drafting pattern: millimetres on paper. */
export const presets: { name: string; grids: HatchGrid[] }[] = [
  { name: "Diagonal", grids: [line(45, 3)] },
  { name: "Crosshatch", grids: [line(45, 3), line(135, 3)] },
  { name: "Dashed", grids: [line(45, 3, [4, 2])] },
  { name: "Double line", grids: [line(45, 5), { ...line(45, 5), originY: 1.5 }] },
  { name: "Tiles", grids: [line(0, 5), line(90, 5)] },
  { name: "Bricks", grids: [line(0, 3), { ...line(90, 5), shift: 3, segments: [3, 3] }] },
  { name: "Dots", grids: [line(0, 2, [0, 2])] },
];

function line(angle: number, offset: number, segments: number[] = []): HatchGrid {
  return { angle, originX: 0, originY: 0, shift: 0, offset, segments };
}

// ---- Shapes of the drawing: every one ends as straight pieces

export function rectangle(x1: number, y1: number, x2: number, y2: number): HatchLine[] {
  return polyline([
    [x1, y1],
    [x2, y1],
    [x2, y2],
    [x1, y2],
    [x1, y1],
  ]);
}

export function circle(x: number, y: number, radius: number, pieces = 24): HatchLine[] {
  return polyline(
    Array.from({ length: pieces + 1 }, (_, index) => {
      const angle = (2 * Math.PI * index) / pieces;
      return [x + radius * Math.cos(angle), y + radius * Math.sin(angle)];
    }),
  );
}

export function polyline(points: number[][]): HatchLine[] {
  return points.slice(1).map(([x2, y2], index) => ({ x1: points[index][0], y1: points[index][1], x2, y2 }));
}

/** A freehand stroke with only the points that matter (Douglas–Peucker). */
export function simplify(points: number[][], tolerance: number): number[][] {
  if (points.length < 3) return points;
  const chord = { x1: points[0][0], y1: points[0][1], x2: points[points.length - 1][0], y2: points[points.length - 1][1] };
  let [far, index] = [0, 0];
  for (let i = 1; i < points.length - 1; i++) {
    const distance = distanceTo(chord, points[i][0], points[i][1]);
    if (distance > far) [far, index] = [distance, i];
  }
  if (far <= tolerance) return [points[0], points[points.length - 1]];
  return [...simplify(points.slice(0, index + 1), tolerance).slice(0, -1), ...simplify(points.slice(index), tolerance)];
}

/** The tile around lines taken from Revit: their outline; lines all in one direction get a square. */
export function tileOf(lines: HatchLine[]): Tile {
  const width = Math.max(0, ...lines.flatMap((item) => [item.x1, item.x2]));
  const height = Math.max(0, ...lines.flatMap((item) => [item.y1, item.y2]));
  const longest = Math.max(width, height) || 1;
  return { width: round(width > longest / 1000 ? width : longest), height: round(height > longest / 1000 ? height : longest) };
}
