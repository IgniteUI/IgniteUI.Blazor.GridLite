import { IgcGridLite } from 'igniteui-grid-lite';
import { store } from './script-store.js';

// Grid first: a column upgraded before its grid never passes it later changes (igniteui-grid-lite#95).
// TODO: Remove the define once grid-lite ships the fix.
if (!customElements.get(IgcGridLite.tagName)) {
  customElements.define(IgcGridLite.tagName, IgcGridLite);
}
IgcGridLite.register();

const columnTag = 'igc-grid-lite-column';

// The IgbGridLiteColumn attributes that name a registered script, each with the column property it sets.
const columnScripts = {
  'data-cell-template-script': (column, script) => (column.cellTemplate = script),
  'data-header-template-script': (column, script) => (column.headerTemplate = script),
  'data-sort-comparer-script': (column, script) => (column.sortConfiguration = script && { comparer: script }),
};

// The registered function, or its return value when registered with shouldCall; undefined until the name registers.
function resolveScript(name) {
  const record = store.scripts.get(name);
  if (!record) {
    console.debug(
      `[Ignite UI] script '${name}' is not registered yet; it applies once registerScript('${name}', ...) runs.`,
    );
    return undefined;
  }
  return record.shouldCall ? record.func() : record.func;
}

const columnsIn = (node) => {
  if (node.nodeType !== Node.ELEMENT_NODE) {
    return [];
  }
  return node.matches(columnTag) ? [node] : [...node.querySelectorAll(columnTag)];
};

// [column, attribute] pairs for the script attributes of the columns in a node.
const scriptAttributesIn = (node) =>
  columnsIn(node).flatMap((column) =>
    Object.keys(columnScripts)
      .filter((attribute) => column.hasAttribute(attribute))
      .map((attribute) => [column, attribute]),
  );

// Sets the column property each attribute names; the column passes the change to its grid.
function applyColumnScripts(changes) {
  for (const [column, attribute] of changes) {
    const name = column.getAttribute(attribute);
    columnScripts[attribute](column, name ? resolveScript(name) : undefined);
  }
}

// The grid events, each with the events property that names its script.
const eventScripts = {
  sorting: 'sortingScript',
  sorted: 'sortedScript',
  filtering: 'filteringScript',
  filtered: 'filteredScript',
};

export const blazor_igc_grid_lite = {
  grids: new Map(),
  dotNetRefs: new Map(),
  // An AbortController per grid; aborting it removes that grid's event listeners.
  listeners: new Map(),
  // Per grid: its column observer and the last events from .NET, to re-apply when a script registers.
  scriptStates: new Map(),
  // Rows from setColumnarData, waiting for the grid's renderGrid call.
  pendingData: new Map(),

  // This module's URL, so JSHost imports the same instance (Internal/ColumnarInterop.cs).
  moduleUrl() {
    return import.meta.url;
  },

  renderGrid(dotNetObject, gridElement, options) {
    const config = JSON.parse(options);

    if (!customElements.get('igc-grid-lite')) {
      IgcGridLite.register();
    }

    this.grids.set(config.id, gridElement);
    this.dotNetRefs.set(config.id, dotNetObject);
    this.scriptStates.get(config.id)?.observer.disconnect();
    this.scriptStates.set(config.id, { observer: this.observeColumns(gridElement) });

    // Without config.data the rows came through setColumnarData.
    const pending = this.pendingData.get(config.id);
    this.pendingData.delete(config.id);
    gridElement.data = config.data !== undefined ? config.data : (pending ?? []);

    if (config.autoGenerate !== undefined) {
      gridElement.autoGenerate = config.autoGenerate;
    }

    if (config.adoptRootStyles !== undefined) {
      gridElement.adoptRootStyles = config.adoptRootStyles;
    }

    if (config.sortingOptions) {
      gridElement.sortingOptions = config.sortingOptions;
    }

    if (config.sortingExpressions) {
      // grid-lite 0.12.0 fills in the initial expressions' comparers before the column scripts reach it.
      // TODO: Remove the comparers once grid-lite reads an expression's comparer from its column when it sorts.
      const columns = columnsIn(gridElement);
      gridElement.sortingExpressions = config.sortingExpressions.map((expression) => ({
        ...expression,
        comparer: columns.find((column) => column.field === expression.key)?.sortConfiguration?.comparer,
      }));
    }

    if (config.filterExpressions) {
      gridElement.filterExpressions = config.filterExpressions;
    }

    this.attachListeners(config.id, config.events);
  },

  // Applies the column scripts now and whenever a column or its script attribute changes.
  observeColumns(gridElement) {
    applyColumnScripts(scriptAttributesIn(gridElement));

    const observer = new MutationObserver((records) => {
      for (const record of records) {
        if (record.type === 'childList') {
          applyColumnScripts([...record.addedNodes].flatMap(scriptAttributesIn));
        } else if (record.target.matches(columnTag)) {
          applyColumnScripts([[record.target, record.attributeName]]);
        }
      }
    });
    observer.observe(gridElement, { subtree: true, childList: true, attributeFilter: Object.keys(columnScripts) });
    return observer;
  },

  // Re-applies whatever in each grid names the script.
  scriptRegistered(name) {
    for (const [id, gridElement] of this.grids) {
      applyColumnScripts(
        scriptAttributesIn(gridElement).filter(([column, attribute]) => column.getAttribute(attribute) === name),
      );

      const state = this.scriptStates.get(id);
      if (Object.values(eventScripts).some((key) => state.events?.[key] === name)) {
        this.attachListeners(id, state.events);
      }
    }
  },

  // Listens for the events that have a bound callback or script. A re-render or a changed binding calls this again
  // for the same grid, so its previous listeners go first.
  attachListeners(id, events) {
    const gridElement = this.grids.get(id);
    const dotNetObject = this.dotNetRefs.get(id);

    this.listeners.get(id)?.abort();
    const controller = new AbortController();
    this.listeners.set(id, controller);
    this.scriptStates.get(id).events = events;

    // Scripts listen first and synchronously, so they can cancel the event or change its detail before .NET gets it.
    for (const [type, key] of Object.entries(eventScripts)) {
      const script = events[key] ? resolveScript(events[key]) : undefined;
      if (script) {
        gridElement.addEventListener(type, script, { signal: controller.signal });
      }
    }

    // The returned promise is left to the browser, so a failed .NET handler shows as an unhandled rejection.
    const listen = (type, method, transformDetail = (detail) => detail) => {
      gridElement.addEventListener(type, (e) => dotNetObject.invokeMethodAsync(method, transformDetail(e.detail)), {
        signal: controller.signal,
      });
    };

    /**
     * Transform conditions as names only to match .NET model. grid-lite 0.12.0 still reports
     * a condition as either that name or operation object `({ name, label, unary, logic })`.
     * Safely support both. TODO: Remove once grid-lite updates condition handling.
     */
    const withConditionsAsNames = (expressions) =>
      expressions.map((expression) => {
        const { condition } = expression;
        return { ...expression, condition: typeof condition === 'string' ? condition : condition?.name };
      });

    if (events.hasSorting) {
      listen('sorting', 'JSSorting');
    }

    if (events.hasSorted) {
      listen('sorted', 'JSSorted');
    }

    if (events.hasFiltering) {
      listen('filtering', 'JSFiltering', (detail) => ({
        ...detail,
        expressions: withConditionsAsNames(detail.expressions),
      }));
    }

    if (events.hasFiltered) {
      listen('filtered', 'JSFiltered', (detail) => ({ ...detail, state: withConditionsAsNames(detail.state) }));
    }
  },

  updateGrid(id, options) {
    const grid = this.grids.get(id);
    if (!grid) return;

    const config = JSON.parse(options);

    if (config.data !== undefined) {
      grid.data = config.data;
    }

    if (config.autoGenerate !== undefined) {
      grid.autoGenerate = config.autoGenerate;
    }

    if (config.adoptRootStyles !== undefined) {
      grid.adoptRootStyles = config.adoptRootStyles;
    }

    if (config.sortingOptions !== undefined) {
      grid.sortingOptions = config.sortingOptions;
    }

    if (config.sortingExpressions !== undefined) {
      grid.sortingExpressions = config.sortingExpressions;
    }

    if (config.filterExpressions !== undefined) {
      grid.filterExpressions = config.filterExpressions;
    }

    if (config.events !== undefined) {
      this.attachListeners(id, config.events);
    }
  },

  sort(id, expressions) {
    const grid = this.grids.get(id);
    if (grid) {
      const sortExpressions = JSON.parse(expressions);
      grid.sort(Array.isArray(sortExpressions) ? sortExpressions : [sortExpressions]);
    }
  },

  clearSort(id, key) {
    const grid = this.grids.get(id);
    if (grid) {
      grid.clearSort(key);
    }
  },

  filter(id, expressions) {
    const grid = this.grids.get(id);
    if (grid) {
      const filterExpressions = JSON.parse(expressions);
      grid.filter(Array.isArray(filterExpressions) ? filterExpressions : [filterExpressions]);
    }
  },

  clearFilter(id, key) {
    const grid = this.grids.get(id);
    if (grid) {
      grid.clearFilter(key);
    }
  },

  getColumns(id) {
    const grid = this.grids.get(id);
    return grid ? grid.columns : [];
  },

  navigateTo(id, row, field, activate) {
    const grid = this.grids.get(id);
    if (grid) {
      grid.navigateTo(row, { column: field, activate });
    }
  },

  destroyGrid(id) {
    this.pendingData.delete(id);
    const grid = this.grids.get(id);
    if (grid) {
      this.listeners.get(id)?.abort();
      this.listeners.delete(id);
      this.scriptStates.get(id)?.observer.disconnect();
      this.scriptStates.delete(id);
      this.grids.delete(id);
      this.dotNetRefs.delete(id);
    }
  },

  // TODO: getDataView/getTotalItems read the element's dataView/totalItems getters; not wired to .NET yet.
  getDataView(id) {
    const grid = this.grids.get(id);
    return grid ? grid.dataView : [];
  },

  getTotalItems(id) {
    const grid = this.grids.get(id);
    return grid ? grid.totalItems : 0;
  },
};

store.events.addEventListener('registered', (e) => blazor_igc_grid_lite.scriptRegistered(e.detail));

// Column kinds, as in Internal/ColumnarBatch.cs (ColumnarKind); numbers (0) are the default.
const BOOLEAN = 1;
const STRING = 2;
const OBJECT = 3;
const JSON_TEXT = 4;
const LIST = 5;
const KIND_MASK = 7;
const MISSING_AS_NULL = 8;

let utf16Decoder;

/**
 * Called synchronously through [JSImport] on Blazor WebAssembly (Internal/ColumnarInterop.cs) instead of sending
 * `data` in the config. Builds the same rows JSON.parse would. With `render`, they wait for renderGrid; otherwise they
 * replace the grid's data.
 */
export function setColumnarData(id, render, count, names, kinds, parents, sizes, numbers, chars, lengths) {
  const grid = blazor_igc_grid_lite.grids.get(id);
  if (!render && !grid) {
    return;
  }

  // MemoryViews are only valid during this call: copy them out.
  const rows = decodeColumnarRows(
    count,
    names,
    kinds.slice(),
    parents.slice(),
    sizes.slice(),
    numbers.slice(),
    chars.slice(),
    lengths.slice(),
  );

  if (render) {
    blazor_igc_grid_lite.pendingData.set(id, rows);
  } else {
    grid.data = rows;
  }
}

function decodeColumnarRows(count, names, kinds, parents, sizes, numbers, chars, lengths) {
  // All strings in one decode; ignoreBOM keeps a leading U+FEFF as text.
  if (!utf16Decoder) {
    utf16Decoder = new TextDecoder('utf-16le', { ignoreBOM: true });
  }
  const text = chars.length > 0 ? utf16Decoder.decode(chars) : '';

  // Each column owns sizes[c] slots: of `numbers` for numbers, booleans and objects, of `lengths` for strings, JSON
  // text and collections. String and JSON text is back to back in `text`, column after column.
  const columnCount = names.length;
  const slotAt = new Array(columnCount);
  const textAt = new Array(columnCount);
  const children = Array.from({ length: columnCount }, () => []);
  const itemColumns = [];
  let numberSlot = 0;
  let lengthSlot = 0;
  let textPosition = 0;
  for (let c = 0; c < columnCount; c++) {
    const kind = kinds[c] & KIND_MASK;
    if (kind === STRING || kind === JSON_TEXT || kind === LIST) {
      slotAt[c] = lengthSlot;
      if (kind !== LIST) {
        textAt[c] = textPosition;
        for (let i = 0; i < sizes[c]; i++) {
          const length = lengths[lengthSlot + i];
          if (length > 0) {
            textPosition += length;
          }
        }
      }
      lengthSlot += sizes[c];
    } else {
      slotAt[c] = numberSlot;
      numberSlot += sizes[c];
    }
    (parents[c] < 0 ? itemColumns : children[parents[c]]).push(c);
  }

  const rows = new Array(count);
  for (let i = 0; i < count; i++) {
    rows[i] = {};
  }
  for (const c of itemColumns) {
    valuesOf(c, rows);
  }
  return rows;

  // A column's value per slot. A missing value is null when the column writes it, else undefined (no key). With
  // `targets` (the objects of its table's rows; null or undefined where there is none), the values are set on them as
  // they are read; otherwise they are returned.
  function valuesOf(c, targets) {
    const kind = kinds[c] & KIND_MASK;
    const missing = (kinds[c] & MISSING_AS_NULL) !== 0 ? null : undefined;
    const name = names[c];
    const size = sizes[c];
    const at = slotAt[c];
    const values = targets ? undefined : new Array(size);
    const put = (i, value) => {
      if (values) {
        values[i] = value;
      } else if (targets[i] != null && value !== undefined) {
        targets[i][name] = value;
      }
    };

    switch (kind) {
      case STRING:
      case JSON_TEXT: {
        let position = textAt[c];
        for (let i = 0; i < size; i++) {
          const length = lengths[at + i];
          if (length < 0) {
            put(i, missing);
            continue;
          }
          const value = text.substring(position, position + length);
          position += length;
          put(i, kind === JSON_TEXT ? JSON.parse(value) : value);
        }
        break;
      }
      case LIST: {
        // The one child column holds every row's elements back to back.
        const elements = valuesOf(children[c][0]);
        let element = 0;
        for (let i = 0; i < size; i++) {
          const length = lengths[at + i];
          if (length < 0) {
            put(i, missing);
            continue;
          }
          put(i, elements.slice(element, element + length));
          element += length;
        }
        break;
      }
      case OBJECT: {
        const objects = new Array(size);
        for (let i = 0; i < size; i++) {
          objects[i] = numbers[at + i] === numbers[at + i] ? {} : missing;
        }
        for (const child of children[c]) {
          valuesOf(child, objects);
        }
        for (let i = 0; i < size; i++) {
          put(i, objects[i]);
        }
        break;
      }
      default: {
        for (let i = 0; i < size; i++) {
          const value = numbers[at + i];
          put(i, value !== value ? missing : kind === BOOLEAN ? value === 1 : value);
        }
      }
    }
    return values;
  }
}
