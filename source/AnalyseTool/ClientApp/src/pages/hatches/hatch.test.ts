import assert from "node:assert/strict";
import { test } from "node:test";
import { distanceTo, drawingToGrids, lineToGrid, parseDashes, rectangle, simplify, strokesOf, tileOf } from "./hatch.ts";

type Line = { x1: number; y1: number; x2: number; y2: number };
const tile = { width: 250, height: 150 };

/** Whether a point is on one of the strokes. */
const covered = (strokes: Line[], x: number, y: number) => strokes.some((stroke) => distanceTo(stroke, x, y) < 0.01);

/** The pattern has the line in every tile, at its place, and nothing else. */
function assertRepeats(line: Line, size: { width: number; height: number }) {
  const { grid, error } = lineToGrid(line, size);
  assert.ok(error < 1e-6, `turned by ${error}`);
  const box = { left: -size.width, bottom: -size.height, right: 2 * size.width, top: 2 * size.height };
  const { strokes, complete } = strokesOf([grid], box);
  assert.ok(complete);
  for (const [i, j] of [[0, 0], [1, 0], [0, 1], [-1, 1], [1, -1]]) {
    for (const t of [0.001, 0.3, 0.5, 0.999]) {
      const x = line.x1 + t * (line.x2 - line.x1) + i * size.width;
      const y = line.y1 + t * (line.y2 - line.y1) + j * size.height;
      if (x > box.left && x < box.right && y > box.bottom && y < box.top) assert.ok(covered(strokes, x, y), `missing at ${x}, ${y}`);
    }
  }
  // As much ink as one line per tile
  const inside = strokes.reduce((sum, s) => sum + clippedLength(s, { left: 0, bottom: 0, right: size.width, top: size.height }), 0);
  assert.ok(Math.abs(inside - Math.hypot(line.x2 - line.x1, line.y2 - line.y1)) < 0.01, `ink ${inside}`);
}

function clippedLength(s: Line, box: { left: number; bottom: number; right: number; top: number }) {
  let [from, to] = [0, 1];
  const [dx, dy] = [s.x2 - s.x1, s.y2 - s.y1];
  for (const [p, q] of [[-dx, s.x1 - box.left], [dx, box.right - s.x1], [-dy, s.y1 - box.bottom], [dy, box.top - s.y1]]) {
    if (Math.abs(p) < 1e-9) {
      if (q < 0) return 0;
    } else if (p < 0) from = Math.max(from, q / p);
    else to = Math.min(to, q / p);
  }
  return Math.max(0, to - from) * Math.hypot(dx, dy);
}

test("a line of any direction on the snap grid repeats in every tile", () => {
  // Odd places, so that no stroke runs along the edge of the tile
  for (const [dx, dy] of [[1, 0], [0, 1], [1, 1], [3, 2], [-3, 2], [2, -5], [-4, -1], [7, 3]]) {
    const start = { x: 113, y: 67 };
    assertRepeats({ x1: start.x, y1: start.y, x2: start.x + (dx * tile.width) / 10, y2: start.y + (dy * tile.height) / 10 }, tile);
  }
});

test("a line across the edge of the tile comes in again at the other side", () => {
  assertRepeats({ x1: 200, y1: 20, x2: 300, y2: 80 }, tile);
});

test("a line from edge to edge is solid", () => {
  const { grid } = lineToGrid({ x1: 0, y1: 75, x2: 250, y2: 75 }, tile);
  assert.deepEqual(grid, { angle: 0, originX: 0, originY: 75, shift: 0, offset: 150, segments: [] });
});

test("a direction that never repeats is turned a little, and says how much", () => {
  const line = { x1: 0, y1: 0, x2: 100, y2: 100 * Math.SQRT2 };
  const { grids, error } = drawingToGrids([line], { width: 100, height: 100 });
  assert.equal(grids.length, 1);
  assert.ok(error > 0 && error < 1);
});

test("the same line in two tiles is one line", () => {
  const { grids } = drawingToGrids([{ x1: 10, y1: 10, x2: 60, y2: 10 }, { x1: 260, y1: 160, x2: 310, y2: 160 }, { x1: 5, y1: 5, x2: 5, y2: 5 }], tile);
  assert.equal(grids.length, 1);
});

test("bricks of a .pat file: the joints of the next course are moved", () => {
  const { strokes } = strokesOf([{ angle: 90, originX: 0, originY: 0, shift: 75, offset: 125, segments: [75, 75] }], { left: -1, bottom: 0, right: 251, top: 150 });
  assert.ok(covered(strokes, 0, 40) && !covered(strokes, 0, 100));
  assert.ok(covered(strokes, 125, 100) && !covered(strokes, 125, 40));
});

test("a pattern too dense to show stops", () => {
  const { complete, strokes } = strokesOf([{ angle: 0, originX: 0, originY: 0, shift: 0, offset: 0.0001, segments: [] }], { left: 0, bottom: 0, right: 100, top: 100 }, 500);
  assert.equal(complete, false);
  assert.ok(strokes.length < 600);
});

test("dashes as typed", () => {
  assert.deepEqual(parseDashes("10, 5"), [10, 5]);
  assert.deepEqual(parseDashes(""), []);
  assert.equal(parseDashes("10"), null);
  assert.equal(parseDashes("10 -5"), null);
  assert.equal(parseDashes("10 0"), null);
  // A decimal comma, as in the number fields; what could be either is no list
  assert.deepEqual(parseDashes("2,5 1,5"), [2.5, 1.5]);
  assert.deepEqual(parseDashes("2,5, 1.5; 3 , 4"), [2.5, 1.5, 3, 4]);
  assert.equal(parseDashes("2,5,1,5"), null);
  assert.equal(parseDashes("10,5"), null);
});

test("a frame around the tile is two solid families, not four", () => {
  const { grids } = drawingToGrids(rectangle(0, 0, 249.99999999, 150), tile);
  assert.equal(grids.length, 2);
  assert.ok(grids.every((grid) => grid.segments.length === 0));
});

test("a freehand stroke keeps its corners only", () => {
  assert.deepEqual(simplify([[0, 0], [5, 0.01], [10, 0], [10, 5], [10, 10]], 0.1), [[0, 0], [10, 0], [10, 10]]);
});

test("the tile of lines in one direction is a square", () => {
  assert.deepEqual(tileOf([{ x1: 0, y1: 0, x2: 40, y2: 0 }]), { width: 40, height: 40 });
  assert.deepEqual(tileOf(rectangle(0, 0, 40, 20)), { width: 40, height: 20 });
});
