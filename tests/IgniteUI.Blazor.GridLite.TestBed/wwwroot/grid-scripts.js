import { registerScript, html } from './_content/IgniteUI.Blazor.GridLite/api.js';

registerScript('testbed.productCell', ({ value }) => html`<strong class="product-cell">${value}</strong>`);
registerScript('testbed.priceHeader', () => html`<em class="price-header">Price (USD)</em>`);
registerScript('testbed.byLength', (a, b) => a.length - b.length);
