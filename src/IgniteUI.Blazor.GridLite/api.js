// Public module, served at _content/IgniteUI.Blazor.GridLite/api.js; typings in api.d.ts. Does not load the grid.
import { html } from 'lit-html';
import { store } from './script-store.js';

export { html };

// igniteui-webcomponents' own functions; the icon registry is one instance on globalThis, shared by every bundle.
export { registerIcon, registerIconFromText, setIconRef } from 'igniteui-webcomponents';

// igniteui-webcomponents' own function; it announces the theme on globalThis, so every bundle follows.
export { configureTheme } from 'igniteui-webcomponents';

export function registerScript(name, func, shouldCall = false) {
  store.scripts.set(name, { shouldCall, func });
  store.events.dispatchEvent(new CustomEvent('registered', { detail: name }));
}

export function removeScript(name) {
  store.scripts.delete(name);
}
