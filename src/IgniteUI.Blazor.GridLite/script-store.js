// The script registry shared on globalThis by every Ignite UI for Blazor package's api.js. A frozen cross-package
// contract: data only, no methods; a shape change needs a new key version.
//   scripts: Map<string, { shouldCall: boolean, func: Function }>
//   events:  dispatches CustomEvent('registered', { detail: name }) after each registerScript
export const store = (globalThis[Symbol.for('igniteui.blazor.scripts.v1')] ??= {
  scripts: new Map(),
  events: new EventTarget(),
});
