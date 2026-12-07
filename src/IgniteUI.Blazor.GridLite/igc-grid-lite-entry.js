import { IgcGridLite } from 'igniteui-grid-lite';

// Register the component
IgcGridLite.register();

export const blazor_igc_grid_lite = {
  grids: new Map(),
  dotNetRefs: new Map(),
  // An AbortController per grid; aborting it removes that grid's event listeners.
  listeners: new Map(),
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
      gridElement.sortingExpressions = config.sortingExpressions;
    }

    if (config.filterExpressions) {
      gridElement.filterExpressions = config.filterExpressions;
    }

    this.grids.set(config.id, gridElement);
    this.dotNetRefs.set(config.id, dotNetObject);
    this.attachListeners(config.id, config.events);
  },

  // Listens for the events that have a bound callback. A re-render or a changed binding calls this again
  // for the same grid, so its previous listeners go first.
  attachListeners(id, events) {
    const gridElement = this.grids.get(id);
    const dotNetObject = this.dotNetRefs.get(id);

    this.listeners.get(id)?.abort();
    const controller = new AbortController();
    this.listeners.set(id, controller);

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

    // TODO: the sorting and filtering handlers cannot cancel: grid-lite reads dispatchEvent's result synchronously,
    // so a preventDefault after the .NET call would come too late. Cancelling needs a client-side script parameter
    // (the *Script pattern, e.g. IgbCombo.ItemTemplateScript) or a synchronous callback.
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
      this.listeners.get(id).abort();
      this.listeners.delete(id);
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

// Column kinds, as in Internal/ColumnarBatch.cs (ColumnarKind).
const NUMBER = 0;
const BOOLEAN = 1;
const STRING = 2;
const OBJECT = 3;
const KIND_MASK = 3;
const MISSING_AS_NULL = 4;

let utf16Decoder;

/**
 * Called synchronously through [JSImport] on Blazor WebAssembly (Internal/ColumnarInterop.cs) instead of sending
 * `data` in the config. Builds the same rows JSON.parse would. With `render`, they wait for renderGrid; otherwise they
 * replace the grid's data.
 */
export function setColumnarData(id, render, count, names, kinds, parents, numbers, chars, lengths) {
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

function decodeColumnarRows(count, names, kinds, parents, numbers, chars, lengths) {
  // All strings in one decode; ignoreBOM keeps a leading U+FEFF as text.
  if (!utf16Decoder) {
    utf16Decoder = new TextDecoder('utf-16le', { ignoreBOM: true });
  }
  const text = chars.length > 0 ? utf16Decoder.decode(chars) : '';

  // Each column owns `count` slots of `numbers` or `lengths`; string columns' text is back to back in `text`.
  const columns = [];
  let numberBlock = 0;
  let stringBlock = 0;
  let textAt = 0;
  for (let c = 0; c < names.length; c++) {
    const kind = kinds[c] & KIND_MASK;
    const column = {
      name: names[c],
      kind,
      parent: parents[c],
      missingAsNull: (kinds[c] & MISSING_AS_NULL) !== 0,
      base: 0,
      at: 0,
    };
    if (kind === STRING) {
      column.base = count * stringBlock++;
      column.at = textAt;
      for (let i = 0; i < count; i++) {
        const length = lengths[column.base + i];
        if (length > 0) {
          textAt += length;
        }
      }
    } else {
      column.base = count * numberBlock++;
    }
    columns.push(column);
  }

  // Per row, the nested object each object column made (undefined where it is missing). A nested object's
  // properties come after its column, so their target is always set first.
  const objects = new Array(columns.length);
  const rows = new Array(count);
  for (let i = 0; i < count; i++) {
    const row = {};
    for (let c = 0; c < columns.length; c++) {
      const column = columns[c];
      const target = column.parent < 0 ? row : objects[column.parent];
      if (column.kind === STRING) {
        const length = lengths[column.base + i];
        if (length >= 0) {
          // Text is sent even under a missing object, so the position moves on regardless.
          const at = column.at;
          column.at += length;
          if (target) {
            target[column.name] = text.substring(at, at + length);
          }
        } else if (target && column.missingAsNull) {
          target[column.name] = null;
        }
        continue;
      }

      const value = numbers[column.base + i];
      if (column.kind === OBJECT) {
        objects[c] = target && value === value ? {} : undefined;
      }
      if (!target) {
        continue;
      }
      if (value === value) {
        target[column.name] = column.kind === OBJECT ? objects[c] : column.kind === BOOLEAN ? value === 1 : value;
      } else if (column.missingAsNull) {
        target[column.name] = null;
      }
    }
    rows[i] = row;
  }

  return rows;
}
