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

// [column, attribute] pairs for the script attributes a column has.
const scriptAttributesOf = (column) =>
  Object.keys(columnScripts)
    .filter((attribute) => column.hasAttribute(attribute))
    .map((attribute) => [column, attribute]);

const columnsIn = (node) =>
  node.nodeType !== Node.ELEMENT_NODE ? [] : node.matches(columnTag) ? [node] : [...node.querySelectorAll(columnTag)];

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

  renderGrid(dotNetObject, gridElement, options) {
    const config = JSON.parse(options);

    if (!customElements.get('igc-grid-lite')) {
      IgcGridLite.register();
    }

    this.grids.set(config.id, gridElement);
    this.dotNetRefs.set(config.id, dotNetObject);
    this.scriptStates.get(config.id)?.observer.disconnect();
    this.scriptStates.set(config.id, { observer: this.observeColumns(gridElement) });

    gridElement.data = config.data;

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
    applyColumnScripts(columnsIn(gridElement).flatMap(scriptAttributesOf));

    const observer = new MutationObserver((records) => {
      const changes = records.flatMap((record) =>
        record.type === 'attributes'
          ? record.target.matches(columnTag)
            ? [[record.target, record.attributeName]]
            : []
          : [...record.addedNodes].flatMap(columnsIn).flatMap(scriptAttributesOf),
      );
      applyColumnScripts(changes);
    });
    observer.observe(gridElement, { subtree: true, childList: true, attributeFilter: Object.keys(columnScripts) });
    return observer;
  },

  // Re-applies whatever in each grid names the script.
  scriptRegistered(name) {
    for (const [id, gridElement] of this.grids) {
      const changes = columnsIn(gridElement)
        .flatMap(scriptAttributesOf)
        .filter(([column, attribute]) => column.getAttribute(attribute) === name);
      applyColumnScripts(changes);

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
    const grid = this.grids.get(id);
    if (grid) {
      this.listeners.get(id).abort();
      this.listeners.delete(id);
      this.scriptStates.get(id).observer.disconnect();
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
