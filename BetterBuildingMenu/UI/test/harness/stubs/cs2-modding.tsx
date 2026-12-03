// getModule under the harness: what a test or the harness's fakes supply
// (vanillaFakes.tsx), else a class proxy for a stylesheet, else undefined.
const defaults: Record<string, Record<string, unknown>> = {};
let registry: Record<string, Record<string, unknown>> = {};

const copy = (from: Record<string, Record<string, unknown>>) =>
  Object.fromEntries(Object.entries(from).map(([path, exports]) => [path, { ...exports }]));

/** The harness's standing answers, which resetModules returns to. */
export function setDefaultModule(modulePath: string, name: string, value: unknown): void {
  (defaults[modulePath] ??= {})[name] = value;
  (registry[modulePath] ??= {})[name] = value;
}
/** Test seam: let a test supply a vanilla component the game would provide. */
export function setModule(modulePath: string, name: string, value: unknown): void {
  (registry[modulePath] ??= {})[name] = value;
}
/** Test seam: forget anything a test supplied, keeping the harness's fakes. */
export function resetModules(): void {
  registry = copy(defaults);
}
export function getModule(modulePath: string, name: string): unknown {
  if (registry[modulePath]?.[name] !== undefined) return registry[modulePath][name];
  if (modulePath.endsWith(".scss") && name === "classes") return new Proxy({}, { get: (_, key) => (typeof key === "string" ? `vanilla-${key}` : "") });
  return undefined;
}
export type ModuleRegistryExtend = (component: (props: Record<string, unknown>) => unknown) => (props: Record<string, unknown>) => unknown;
export type ModuleRegistry = unknown;
export type ModRegistrar = (registry: unknown) => void;
