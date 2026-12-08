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
