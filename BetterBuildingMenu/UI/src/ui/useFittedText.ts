import { useRef, useState, type Dispatch, type MutableRefObject, type RefObject, type SetStateAction } from "react";
import { fitLabelToWidth } from "domain/catalog/buildingGroups";
import { useSettledMeasure } from "ui/useSettledMeasure";

/** A one-line label cut to the room it was drawn in, and the two elements that room is read from. */
export interface FittedText {
  /** The label with a "…" where it had to be cut, or the fallback until a settled read has fitted it. */
  text: string;
  /**
   * The span the text is drawn in. It must GROW to the room it has: a box that
   * shrinks to its text feeds its own cut back into the next read.
   */
  boxRef: RefObject<HTMLSpanElement>;
  /** An unseen, unwrapped span holding the whole label: the width the label needs. */
  probeRef: RefObject<HTMLSpanElement>;
}

export interface FittedTextOptions {
  /** What to draw before the first settled read for this label. The label itself by default. */
  fallback?: string;
  /** Called on every settled read, before the fit, for a caller that reads something else off the same layout. */
  onRead?: () => void;
}

/** A fit belongs to the label it was measured for, so a new label never shows the old one's cut. */
type Fit = { label: string; text: string };

type FitDeps = readonly [
  label: string,
  probeRef: RefObject<HTMLSpanElement>,
  setFit: Dispatch<SetStateAction<Fit | null>>,
  onRead: MutableRefObject<(() => void) | undefined>,
];

/** Cuts the label to what its box was given, against the whole label's width; one reader for every label. */
const fitToBox = (box: HTMLSpanElement, [label, probeRef, setFit, onRead]: FitDeps) => {
  onRead.current?.();

  const available = box.clientWidth;
  const needed = probeRef.current?.scrollWidth ?? 0;

  // A box that has not been laid out reports 0. Keep what is shown rather
  // than fit to a width that is not real.
  if (available <= 0 || needed <= 0) return;

  const text = fitLabelToWidth(label, available, needed);
  setFit((current) => (current !== null && current.label === label && current.text === text ? current : { label, text }));
};

/**
 * A label cut to the width it was actually given, with the "…" Cohtml never
 * draws for `text-overflow`. The read settles like every other measurement
 * here: in the render's own tick Cohtml reports the previous text's width. The
 * box and the probe are both watched, so a resize, a changed label or a font
 * swap each re-fit.
 */
export function useFittedText(label: string, { fallback = label, onRead }: FittedTextOptions = {}): FittedText {
  const boxRef = useRef<HTMLSpanElement>(null);
  const probeRef = useRef<HTMLSpanElement>(null);
  const [fit, setFit] = useState<Fit | null>(null);
  // The caller may hand a fresh callback every render; the read goes through whichever is current.
  const latestOnRead = useRef(onRead);
  latestOnRead.current = onRead;

  useSettledMeasure(boxRef, fitToBox, [label, probeRef, setFit, latestOnRead] as const, [probeRef]);

  return { text: fit !== null && fit.label === label ? fit.text : fallback, boxRef, probeRef };
}
