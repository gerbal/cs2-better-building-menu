import { useEffect, useState } from "react";

import { viewportWidthRem } from "domain/layout/assetMenuLayout";

/** The probe's width in rem: long, so a pixel's rounding is a small error. */
const PROBE_REM = 1000;

interface ViewportRem {
  width: number;
  height: number;
}

type Listener = (viewport: ViewportRem) => void;

const UNMEASURED: ViewportRem = { width: Number.NaN, height: Number.NaN };

const listeners = new Set<Listener>();
let current: ViewportRem = UNMEASURED;
let probe: HTMLDivElement | null = null;
let observer: ResizeObserver | null = null;
let outer = 0;
let inner = 0;

const same = (a: number, b: number) => a === b || (Number.isNaN(a) && Number.isNaN(b));

function read(): void {
  // One rem-per-pixel ratio off the probe's width serves both sides.
  const probePx = probe?.getBoundingClientRect().width;
  const next = {
    width: viewportWidthRem(window.innerWidth, probePx, PROBE_REM),
    height: viewportWidthRem(window.innerHeight, probePx, PROBE_REM),
  };
  // NaN is never equal to itself, so an unmeasured reading never notifies twice.
  if (same(next.width, current.width) && same(next.height, current.height)) return;
  current = next;
  listeners.forEach((listener) => listener(current));
}

// Two frames, as everywhere in this UI: Cohtml relayouts a frame late, and a
// rect read in the tick of a change is the old one.
function schedule(): void {
  cancelAnimationFrame(outer);
  cancelAnimationFrame(inner);
  outer = requestAnimationFrame(() => {
    inner = requestAnimationFrame(read);
  });
}

function start(): void {
  if (probe || typeof document === "undefined" || !document.body) return;

  probe = document.createElement("div");
  // Laid out but never seen or hit. A rem size change (the game's interface
  // scaling, a resolution change with it on) resizes the probe; a window
  // resize without one fires the window's event.
  probe.style.position = "absolute";
  probe.style.left = "0";
  probe.style.top = "0";
  probe.style.width = `${PROBE_REM}rem`;
  probe.style.height = "1px";
  probe.style.visibility = "hidden";
  probe.style.pointerEvents = "none";
  document.body.appendChild(probe);

  observer = typeof ResizeObserver === "function" ? new ResizeObserver(schedule) : null;
  observer?.observe(probe);
  window.addEventListener("resize", schedule);
  schedule();
}

function stop(): void {
  observer?.disconnect();
  observer = null;
  window.removeEventListener("resize", schedule);
  cancelAnimationFrame(outer);
  cancelAnimationFrame(inner);
  probe?.remove();
  probe = null;
  current = UNMEASURED;
}

function useViewportRem(): ViewportRem {
  const [viewport, setViewport] = useState(current);

  useEffect(() => {
    listeners.add(setViewport);
    start();
    setViewport(current);

    return () => {
      listeners.delete(setViewport);
      if (listeners.size === 0) stop();
    };
  }, []);

  return viewport;
}

/**
 * The screen's width in rem, measured; NaN until the first reading, which the
 * layout takes as the 1920 it was drawn at. One probe however many callers,
 * and gone when the last of them unmounts.
 */
export function useViewportWidthRem(): number {
  return useViewportRem().width;
}

/**
 * The screen's height in rem, measured off the same probe; NaN until the first
 * reading, which caps nothing. 1080 with the game's interface scaling on, the
 * pixel height with it off.
 */
export function useViewportHeightRem(): number {
  return useViewportRem().height;
}
