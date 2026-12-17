// Public module, served at _content/IgniteUI.Blazor.GridLite/api.js; typings in api.d.ts. Does not load the grid.
import { registerIconFromText as igcRegisterIconFromText, setIconRef as igcSetIconRef } from 'igniteui-webcomponents';
import { html } from 'lit-html';
import { store } from './script-store.js';

export { html };

// igniteui-webcomponents' own functions; the icon registry is one instance on globalThis, shared by every bundle.
// All three return a Promise, as in IgniteUI.Blazor.Lite's api.js; the two wrapped ones still register synchronously.
export { registerIcon } from 'igniteui-webcomponents';
export const registerIconFromText = async (...args) => igcRegisterIconFromText(...args);
export const setIconRef = async (...args) => igcSetIconRef(...args);

// igniteui-webcomponents' own function; it announces the theme on globalThis, so every bundle follows.
export { configureTheme } from 'igniteui-webcomponents';

export function registerScript(name, func, shouldCall = false) {
  store.scripts.set(name, { shouldCall, func });
  store.events.dispatchEvent(new CustomEvent('registered', { detail: name }));
}

export function removeScript(name) {
  store.scripts.delete(name);
}
