// Public module, served at _content/IgniteUI.Blazor.GridLite/api.js; typings in api.d.ts. Does not load the grid.
import { html } from 'lit-html';
import { store } from './script-store.js';

export { html };

export function registerScript(name, func, shouldCall = false) {
  store.scripts.set(name, { shouldCall, func });
  store.events.dispatchEvent(new CustomEvent('registered', { detail: name }));
}

export function removeScript(name) {
  store.scripts.delete(name);
}
