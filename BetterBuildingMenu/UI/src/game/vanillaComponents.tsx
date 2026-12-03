import { UniqueFocusKey } from "cs2/bindings";
import { forwardRef, HTMLAttributes, ReactNode, type Ref } from "react";
import { vanillaClasses, vanillaModule } from "game/vanillaModules";

// Prop shapes for the vanilla components this mod draws. The game ships no
// types for them, so these are read off the shipped bundle in the UI developer
// tools at http://localhost:9444/ under Sources -> Index.js. The minifier
// renames locals but keeps destructured property names, so these are the real ones.
type PropsToolButton = {
  focusKey?: UniqueFocusKey | null;
  src: string;
  selected?: boolean;
  multiSelect?: boolean;
  disabled?: boolean;
  tooltip?: string | ReactNode | null;
  selectSound?: any;
  uiTag?: string;
  className?: string;
  children?: ReactNode;
  onSelect?: (x: any) => any;
} & HTMLAttributes<any>;

type PropsSection = {
  title?: string | null;
  uiTag?: string;
  children: string | JSX.Element | JSX.Element[];
};

/**
 * The vanilla components and themes drawn at render time.
 *
 * Looked up on every read rather than once at import, so an extension another
 * mod registers after this bundle loads is the one drawn. Missing, a component
 * is undefined and the render that needed it falls to the extension's boundary;
 * a theme is empty and draws unstyled.
 */
export const Vanilla = {
  get Section(): (props: PropsSection) => JSX.Element {
    return vanillaModule("Section")!;
  },
  get ToolButton(): (props: PropsToolButton) => JSX.Element {
    return vanillaModule("ToolButton")!;
  },
  get toolButtonTheme(): Record<string, string> {
    return vanillaClasses("toolButtonClasses");
  },
  /**
   * The game's "newly unlocked" corner pip. It draws nothing while the game's own
   * Unlock highlights option is off, so drawing it is how that option governs ours.
   * Undefined, not asserted, when the game no longer has it: a missing pip is not
   * worth failing a tile over.
   */
  get UnlockHighlightBadge(): ((props: { className?: string }) => JSX.Element | null) | undefined {
    return vanillaModule("UnlockHighlightBadge");
  },
  get itemGridTheme(): Record<string, string> {
    return vanillaClasses("itemGridClasses");
  },
};

interface PlainTextInputProps {
  value?: string;
  className?: string;
  placeholder?: string | null;
  disabled?: boolean;
  onChange?: (event: unknown) => void;
  "aria-label"?: string;
  "data-invalid"?: string;
}

/** A plain text box with the props our fields pass, for when the game's TextInput has moved. */
export const PlainTextInput = forwardRef(function PlainTextInput(
  { value, className, placeholder, disabled, onChange, ...rest }: PlainTextInputProps,
  ref: Ref<HTMLInputElement>
) {
  return (
    <input
      ref={ref}
      type="text"
      className={className}
      value={value ?? ""}
      placeholder={placeholder ?? undefined}
      disabled={disabled}
      onChange={onChange}
      aria-label={rest["aria-label"]}
      data-invalid={rest["data-invalid"]}
    />
  );
});

/** The game's text box, which our search and range fields draw with. */
export const GameTextInput: any = vanillaModule("TextInput") ?? PlainTextInput;
