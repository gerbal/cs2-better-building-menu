/**
 * The rail's Content writes the game has not shown yet. The toolbar's bindings arrive a frame or
 * more after a write, so a second quick click built from them would undo the first: a write is
 * remembered until the bindings show it, and the next one builds on it meanwhile.
 */

import { assetPackIndex, type ToolbarContentState } from "./assetPackSelection";
import type { ToolbarEntity } from "../menu/toolbarEntity";

/**
 * How long a write may go unseen before the bindings are trusted again. The game shows one
 * within a few frames; one it never shows (rewritten in place, so its binding does not push)
 * must not stand in for the game's state past a quick second click.
 */
export const CONTENT_WRITE_TIMEOUT_MS = 1000;

/** The game's Content state as its bindings render it. */
export interface RenderedContent {
  packs: readonly ToolbarEntity[] | null | undefined;
  vanillaSelected: boolean;
  modsSelected: boolean;
}

/** Writes sent and not yet seen in the bindings, oldest first. */
export interface ContentWritesInFlight {
  /** The rendered state's key when the oldest of them was sent. */
  base: string;
  states: readonly ToolbarContentState[];
  /** When the newest was sent, in milliseconds. */
  sentAt: number;
}

/** One string per state, so a rendered state can be matched to a write. Pack order is not state. */
export function contentKey(state: RenderedContent): string {
  const packs = (state.packs ?? [])
    .map((entity) => assetPackIndex(entity))
    .filter((index): index is number => index !== null)
    .sort((a, b) => a - b);

  return `${packs.join(",")}|${state.vanillaSelected ? 1 : 0}|${state.modsSelected ? 1 : 0}`;
}

function copyOf(state: RenderedContent): ToolbarContentState {
  return { packs: [...(state.packs ?? [])], vanillaSelected: state.vanillaSelected, modsSelected: state.modsSelected };
}

/**
 * The writes still in flight once the bindings render this. The game applies them in order, so the
 * state from before the oldest settles none, and a state two share is the older one's. Showing a
 * write settles it and every older one; anything else means another writer, and the bindings win.
 */
export function settleContentWrites(
  rendered: RenderedContent,
  inFlight: ContentWritesInFlight | null,
  now: number
): ContentWritesInFlight | null {
  if (!inFlight || inFlight.states.length === 0 || now - inFlight.sentAt > CONTENT_WRITE_TIMEOUT_MS) {
    return null;
  }

  const key = contentKey(rendered);

  if (key === inFlight.base) {
    return inFlight;
  }

  for (let i = 0; i < inFlight.states.length; i++) {
    if (contentKey(inFlight.states[i]) === key) {
      const remaining = inFlight.states.slice(i + 1);
      return remaining.length > 0 ? { base: key, states: remaining, sentAt: inFlight.sentAt } : null;
    }
  }

  return null;
}

/** What the next write builds on: the newest write in flight, or else the bindings. */
export function contentToBuildOn(rendered: RenderedContent, inFlight: ContentWritesInFlight | null): ToolbarContentState {
  return copyOf(inFlight && inFlight.states.length > 0 ? inFlight.states[inFlight.states.length - 1] : rendered);
}

/** The writes in flight once this one is sent, from the state it was built on. */
export function withContentWrite(
  rendered: RenderedContent,
  inFlight: ContentWritesInFlight | null,
  written: ToolbarContentState,
  now: number
): ContentWritesInFlight {
  return inFlight
    ? { base: inFlight.base, states: [...inFlight.states, copyOf(written)], sentAt: now }
    : { base: contentKey(rendered), states: [copyOf(written)], sentAt: now };
}

// One game selection, so one record for every panel: each toolbar menu keeps a built
// control pane, and a chip, Clear or Reset in any of them writes the same state.
let pending: ContentWritesInFlight | null = null;

/** Settles the writes the bindings now show; call it whenever they render a new state. */
export function noteRenderedContent(rendered: RenderedContent): void {
  pending = settleContentWrites(rendered, pending, Date.now());
}

/** The Content state the next write builds on. */
export function contentForNextWrite(rendered: RenderedContent): ToolbarContentState {
  noteRenderedContent(rendered);
  return contentToBuildOn(rendered, pending);
}

/** Whether a write is still waiting for the bindings to show it. */
export function contentWriteInFlight(rendered: RenderedContent): boolean {
  noteRenderedContent(rendered);
  return pending !== null;
}

/** Remembers a write until the bindings show it. Call it after contentForNextWrite, with the same state. */
export function rememberContentWrite(rendered: RenderedContent, written: ToolbarContentState): void {
  pending = withContentWrite(rendered, pending, written, Date.now());
}

/** Forgets every write in flight; for tests. */
export function forgetContentWrites(): void {
  pending = null;
}
