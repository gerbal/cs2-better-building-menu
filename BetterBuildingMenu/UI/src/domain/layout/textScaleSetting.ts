import { bindGameValue, GAME_BINDINGS } from "game/gameBindings";

/**
 * The player's text scale, from the game's own ("options", "textScale")
 * binding, which re-fires as the slider moves so an open grid re-lays itself
 * out. Not a mod setting, for the same reason the unit system is not.
 */
export const TextScale$ = bindGameValue<number>(GAME_BINDINGS.textScale, 1);

/** 1 until the binding answers — the game's own default, and the safe one. See bindings/gameSettings. */
export function textScaleOf(scale: unknown): number {
  return typeof scale === "number" && Number.isFinite(scale) && scale > 0 ? scale : 1;
}
