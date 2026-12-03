import type { ReactNode } from "react";
import { VANILLA_MODULES, type VanillaModuleKey } from "../../src/game/vanillaModules";
import { setDefaultModule } from "./stubs/cs2-modding";
import { dataAndAria } from "./props";

/**
 * The game's components, as far as this mod draws them, keyed by the manifest
 * in src/game/vanillaModules.ts: plain elements that keep the props a test
 * asserts on. A stylesheet needs no entry (the getModule stub answers every
 * one with a class proxy), nor does a module the mod only extends.
 */
type Any = Record<string, unknown>;

const ToolButton = ({ children, className, selected, tooltip, onSelect, disabled, ...rest }: Any & { children?: ReactNode }) => (
  <button
    className={className as string}
    title={typeof tooltip === "string" ? tooltip : undefined}
    disabled={disabled as boolean}
    data-selected={selected ? "true" : undefined}
    data-has-select={onSelect ? "true" : undefined}
    {...dataAndAria(rest)}
  >
    {children}
  </button>
);
const Section = ({ title, children }: { title?: string | null; children?: ReactNode }) => <div data-section={title ?? ""}>{children}</div>;
const TextInput = ({ value, className }: { value?: string; className?: string; children?: ReactNode }) => <input className={className} defaultValue={value} />;

// The game's pip draws nothing while its Unlock highlights option is off; the fake is always on.
const UnlockHighlightBadge = ({ className }: { className?: string }) => <div className={className} data-unlock-mark="true" />;

export const VANILLA_FAKES: Partial<Record<VanillaModuleKey, unknown>> = { ToolButton, Section, TextInput, UnlockHighlightBadge };

for (const [key, fake] of Object.entries(VANILLA_FAKES) as [VanillaModuleKey, unknown][]) {
  setDefaultModule(VANILLA_MODULES[key].path, VANILLA_MODULES[key].name, fake);
}
