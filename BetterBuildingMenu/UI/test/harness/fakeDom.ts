/**
 * Just enough of a DOM for the kept asset menu, which builds each panel into an
 * element of its own (document.createElement), portals into it, and moves that
 * element into the game's slot and out again. Node has none of it.
 *
 * An element keeps two child lists apart: `children` is the test renderer's, which
 * a portal into the element renders into, and `nodes` is the DOM's, which
 * appendChild and removeChild move elements between.
 */
export class FakeElement {
  /** What the test renderer drew into this element through a portal. */
  readonly children: unknown[] = [];
  /** The elements moved into this one. */
  nodes: FakeElement[] = [];
  parentNode: FakeElement | null = null;
  className = "";
  // react-dom's createPortal accepts only an element node.
  readonly nodeType = 1;
  readonly style: Record<string, string> = {};
  scrollTop = 0;

  appendChild(child: FakeElement): FakeElement {
    child.parentNode?.removeChild(child);
    this.nodes.push(child);
    child.parentNode = this;
    return child;
  }

  removeChild(child: FakeElement): FakeElement {
    this.nodes = this.nodes.filter((node) => node !== child);
    child.parentNode = null;
    return child;
  }

  remove(): void {
    this.parentNode?.removeChild(this);
  }

  addEventListener(): void {}
  removeEventListener(): void {}
  querySelector(): null {
    return null;
  }
  querySelectorAll(): never[] {
    return [];
  }
  getBoundingClientRect() {
    return { width: 0, height: 0, top: 0, left: 0, right: 0, bottom: 0 };
  }

  // The test renderer asks the portal's container for the refs of what it draws there.
  createNodeMock = (): FakeElement => new FakeElement();
}

const globals = globalThis as unknown as Record<string, unknown>;

/**
 * A document that makes FakeElements, a window, and a frame clock that never runs a
 * frame. Returns the restore.
 */
export function installFakeDom(): () => void {
  const saved = {
    document: globals.document,
    window: globals.window,
    requestAnimationFrame: globals.requestAnimationFrame,
    cancelAnimationFrame: globals.cancelAnimationFrame,
  };

  globals.document = {
    body: new FakeElement(),
    createElement: () => new FakeElement(),
    addEventListener: () => undefined,
    removeEventListener: () => undefined,
    querySelector: () => null,
  };
  globals.window = { innerWidth: 2560, innerHeight: 1440, addEventListener: () => undefined, removeEventListener: () => undefined };
  globals.requestAnimationFrame = () => 0;
  globals.cancelAnimationFrame = () => undefined;

  return () => {
    Object.assign(globals, saved);
  };
}

/** The catalog entries drawn under a node of the test renderer's output, by id, in order. */
export function drawnEntryIds(node: unknown): number[] {
  const instance = node as { props?: Record<string, unknown>; children?: unknown[] } | null;
  const own = instance?.props?.["data-catalog-entry"];

  return [...(typeof own === "number" ? [own] : []), ...(instance?.children ?? []).flatMap(drawnEntryIds)];
}
