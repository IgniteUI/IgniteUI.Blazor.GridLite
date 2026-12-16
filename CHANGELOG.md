# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## Unreleased

📢 A major release: the package targets .NET 10 and .NET 11. Apps on .NET 8 or .NET 9 can stay on 1.x.

This release updates to `igniteui-grid-lite` version `0.12.0` ([see changelog](https://github.com/IgniteUI/igniteui-grid-lite/blob/master/CHANGELOG.md)).

### Added

- The package targets .NET 11 (`net11.0`).
- Client scripts: the `_content/IgniteUI.Blazor.GridLite/api.js` module exports `registerScript`, `removeScript` and lit-html's `html` tag (typings in `api.d.ts`). `*Script` parameters name a registered function:
  - `IgbGridLiteColumn.CellTemplateScript` and `HeaderTemplateScript` render cells and headers.
  - `IgbGridLiteColumn.SortComparerScript` sets a custom sort comparer.
  - `IgbGridLite.SortingScript`, `SortedScript`, `FilteringScript` and `FilteredScript` handle the grid's events in the browser, before the event callbacks. `SortingScript` and `FilteringScript` can cancel or change the operation; the `Sorting` and `Filtering` callbacks are raised either way.

  `IgniteUI.Blazor.Lite` has the same `api.js`; an app can import either one, depending on the packages it uses.

- Icons: `api.js` exports `registerIcon`, `registerIconFromText` and `setIconRef` from `igniteui-webcomponents`.
- Theme: `api.js` exports `configureTheme` from `igniteui-webcomponents`.

### Changed

- On Blazor WebAssembly, `Data` goes to the grid as typed columns through one synchronous call instead of JSON, nested objects and collections included, and arrives as the same rows. 50,000 rows load about 7× faster. Blazor Server, and item types with a converter, number handling or polymorphism of their own, still use JSON.
- On .NET 10, the package requires `Microsoft.AspNetCore.Components.Web` 10.0.16 or later, the first version with the fix for [CVE-2026-136568](https://github.com/advisories/GHSA-rqwp-67g9-2w53).
- `igniteui-webcomponents` dependency is updated to 7.5.0. The grid's surface color now comes from `--ig-surface-base` instead of `--ig-surface-500`. A `:root` override of `--ig-surface-500` still works through the bundled themes; an override scoped to the grid or a container should move to `--ig-surface-base`.

### Removed

- **BREAKING**: The `net8.0` and `net9.0` targets. .NET 8 and .NET 9 reached end of support on 2026-11-10. Apps on those versions can stay on 1.x.

### Fixed

- Changes to `IgbGridLiteColumn` parameters after the first render, such as `Hidden` or `Width`, did not reach the grid. [igniteui-grid-lite#95](https://github.com/IgniteUI/igniteui-grid-lite/issues/95)

## 1.0.0 - 2026-10-12

📢 The first stable release: from here on, a breaking change to the public API comes with a major version.

## 0.11.0 - 2026-10-08

### Changed

- **DEPRECATED**: The bundled theme stylesheets moved from
  ```text
  _content/IgniteUI.Blazor.GridLite/css/themes/
  ```
  to
  ```text
  _content/IgniteUI.Blazor.GridLite/themes/
  ```
  matching the layout the `IgniteUI.Blazor` and `IgniteUI.Blazor.Lite` packages use. The old paths still work, through a stylesheet that imports the theme from its new location, and will be removed in a future release.
- **BREAKING**: `IgbGridLiteFilterExpression.Condition` is a `string`, the name of a grid-lite filter condition, instead of `object`. Its documentation and the README list the names for each column data type. In the `Filtering` and `Filtered` events it holds the condition's name; before, it held grid-lite's condition object as a `JsonElement`.
- **BREAKING**: In the `Filtering` and `Filtered` events, `IgbGridLiteFilterExpression.SearchTerm` holds a `string` or a `double`. Numbers are always `double`: they arrive as JSON numbers, which don't record whether a value was an integer, so a search term set as an `int` comes back as a `double`. While boolean conditions are unary, a `bool` is preserved as well. Only unrecognized values provided by the app stay a `JsonElement` as fallback.
- **BREAKING**: `IgbGridLiteFilterExpression.Criteria` is a `GridLiteFilterCriteria?` (`And`, `Or`) instead of a `string?`, and `IgbGridLiteFilteringEventArgs.Type` is a `GridLiteFilteringType` (`Add`, `Modify`, `Remove`) instead of a `string`.
- **BREAKING**: `IgbGridLiteFilteringEventArgs.Expressions` and `IgbGridLiteFilteredEventArgs.State` are `IReadOnlyList<IgbGridLiteFilterExpression>` instead of `List<IgbGridLiteFilterExpression>`.
- **BREAKING**: Renamed `IgbColumnConfiguration` → `IgbGridLiteColumnConfiguration`, the only public type without `GridLite` in its name.
- **BREAKING**: `GetColumnsAsync` returns `Task<IgbGridLiteColumnConfiguration[]>` instead of a `ValueTask`, like the grid's other methods.
- **BREAKING**: The single-expression overload of `SortAsync` names its parameter `expression` instead of `expressions`. Only calls that name the argument are affected.
- **BREAKING**: `NavigateToAsync` takes its `row` index as an `int` instead of a `long`, like collection indexers and other grids' row-index APIs. Calls passing a `long` need a cast.

### Removed

- **BREAKING**: The members deprecated in 0.10.0: `GridLiteColumnDataType.Date`, `RenderAsync`, `RefreshAsync`, `UpdateDataAsync` and `GridId`.

## 0.10.0 - 2026-09-29

This release updates to `igniteui-grid-lite` version `0.11.0` ([see changelog](https://github.com/IgniteUI/igniteui-grid-lite/blob/master/CHANGELOG.md)), which includes 0.10.0. Its changes are marked "grid-lite" below.

### Added

- grid-lite: the full ARIA grid pattern (roles, row and column counts and indices, `aria-sort`, `aria-selected`), with the filter row exposed as a second header row. Keyboard navigation and clicks move DOM focus to the active cell, so screen readers announce it.
- The package includes `THIRD-PARTY-LICENSES.md` with the license texts of the JavaScript dependencies bundled into the grid's script.
- The library is trim-compatible (`IsTrimmable`). Only the app's own values are serialized with reflection: the `Data` items and the filter expressions' `Condition`/`SearchTerm`. Blazor WebAssembly's default `TrimMode=partial` leaves those types untrimmed. With `TrimMode=full`, a grid with a concrete item type keeps that type's public properties automatically; a component that passes its own generic parameter as `TItem` must annotate it with `[DynamicallyAccessedMembers(PublicProperties)]`, and complex types nested in the item type must be preserved by the app.
- The library's own interop code is AOT-safe: it needs no runtime code generation, and its build rejects any that is added. Native AOT is not claimed, since the app's values above are still serialized with reflection.

### Changed

- grid-lite: row virtualization uses `igc-virtual-scroll` from `igniteui-webcomponents` instead of `@lit-labs/virtualizer`, which grid-lite reports as smoother scrolling and faster sorting and jumps on large data sets. `igniteui-webcomponents` is updated to 7.4.1.
- grid-lite: `NavigateToAsync` without a `field` keeps the current column, so with `activate: true` it activates a cell in that row: in the active column, or the first visible one if no cell is active. Before, it activated nothing.
- The package no longer ships a source map for the grid's script (`blazor-igc-grid-lite.js.map`).
- **BREAKING**: `IgbGridLiteSortingExpression.Key`, `IgbGridLiteFilterExpression.Key`, `IgbGridLiteFilterExpression.Condition` and `IgbColumnConfiguration.Field` are now `required`; object initializers must set them. `IgbGridLiteColumn.Field` is marked `[EditorRequired]`.
- The event-args members the web component always sends are now `required` (only code that constructs event args itself, such as tests, is affected): `IgbGridLiteSortingEventArgs.Expression`, `IgbGridLiteSortedEventArgs.Expression`, `IgbGridLiteFilteringEventArgs.Key`/`Expressions`/`Type` and `IgbGridLiteFilteredEventArgs.Key`/`State`.
- The same event-args members are `init`-only: a handler's changes to them never reached the grid.
- `GetColumnsAsync` returns an empty array instead of `null` when there is no grid on the client. Nullable annotations on the public surface: the optional `key` of `ClearSortAsync`/`ClearFilterAsync` and `field` of `NavigateToAsync` are `string?`. `IgbGridLiteFilterExpression.SearchTerm` and `Criteria` are nullable.
- `UpdateDataAsync`, `SortAsync` and `FilterAsync` throw `ArgumentNullException` for a null argument instead of sending `null` to the grid.
- **BREAKING**: The public methods of `IgbGridLite<TItem>` are no longer `virtual`.
- **BREAKING**: The multi-expression overloads of `SortAsync` and `FilterAsync` take `IEnumerable<T>` instead of `List<T>`. Source-compatible; recompile against the new version.
- `Rendered` fires once, when the grid first renders on the client; it no longer fires again after `RenderAsync` or `RefreshAsync`.
- The grid's methods, such as `SortAsync`, `FilterAsync`, `NavigateToAsync` and `GetColumnsAsync`, wait for the grid's first client render when called before it, instead of doing nothing.
- `IgbGridLite<TItem>` implements `IAsyncDisposable` instead of `IDisposable`, and its disposal completes once the client-side grid is released.
- The grid's script keeps its state in the module instead of on `window`: the undocumented `window.IgcGridLite` and `window.blazor_igc_grid_lite` globals are gone.

### Deprecated

- `GridLiteColumnDataType.Date`: the grid-lite web component has no date data type, so this value behaves like `String`. It will be removed in a future release.
- `RenderAsync` and `RefreshAsync`: the grid renders on its own and updates from its parameters. To show changed data or expressions, assign a new collection instead of changing one in place.
- `UpdateDataAsync`: assign a new collection to `Data` instead.
- `GridId`: not needed to use the grid.

### Fixed

- grid-lite: `Sorting` and `Filtering` fire before the sort or filter is applied, and `Sorted` and `Filtered` after the rows update.
- grid-lite: filters with only OR expressions no longer match every row, and string filter conditions no longer fail on `null` cell values. Filter expressions whose key matches no column are skipped.
- grid-lite: declarative columns inside a wrapping element no longer drop their sibling columns, and navigation skips hidden columns.
- The package includes the XML documentation, so IntelliSense shows the descriptions of the grid's members ([#15](https://github.com/IgniteUI/IgniteUI.Blazor.GridLite/issues/15)).
- A null `Data` no longer causes a client error. Before, a grid rendered without data threw initially, and resetting `Data` to null left the previous rows on screen. Null is now sent as an empty array in both cases.
- Resetting `SortingOptions`, `SortingExpressions` or `FilterExpressions` to null restores the grid's default (multiple sorting, no sort, no filter) on the client.
- The `Sorting` and `Filtering` docs no longer claim the events can cancel or modify the operation; they are notifications.
- `RenderAsync` and `RefreshAsync` no longer add another set of event listeners, which raised every event callback once more per call.
- A `Sorting`, `Sorted`, `Filtering` or `Filtered` callback bound after the grid's first render fires; before, the grid did not listen for it.
- An exception from a `Sorting`, `Sorted`, `Filtering` or `Filtered` handler, or from reading the event's payload, is no longer swallowed; the browser reports it as an unhandled error.
- A grid removed while its script is still loading no longer renders on the client afterwards.

## 0.9.0 - 2026-07-13

This release updates to `igniteui-grid-lite` version `0.9.0` ([see changelog](https://github.com/IgniteUI/igniteui-grid-lite/blob/master/CHANGELOG.md)) with the following changes:

### Added

- Filtering row input enhancements with updated styles and refactored common logic.

### Changed

- Improved sort and filter performance for large data sets by precomputing sort keys and filter expression trees.
- Updated body cell and row theming to use the latest `igniteui-theming` variables.
- Updated `igniteui-webcomponents` to 7.2.0 and other dependencies.

### Fixed

- Body cell and row border styles now use the correct theme variables across default, odd, even, hover, and active states.

## 0.7.1 - 2026-04-29

This release updates to `igniteui-grid-lite` version `0.7.1` ([see changelog](https://github.com/IgniteUI/igniteui-grid-lite/blob/master/CHANGELOG.md)) with the following bug fixes:

### Fixed

- `filterExpressions` and `sortingExpressions` property setters now replace the existing state instead of being additive.
- Setting initial filter/sort state without column configuration no longer crashes.
- Adopted styles are now correctly applied on connected callback.

## 0.6.0 - 2026-03-04

This release updates to `igniteui-grid-lite` version `0.6.0` ([see changelog](https://github.com/IgniteUI/igniteui-grid-lite/blob/master/CHANGELOG.md)) with significant wrapper changes listed below.

### Added

- New `AdoptRootStyles` parameter for property for adopting document-level styles into shadow DOM when using cell and header templates.
- Updated theming and component size handling across grid styles - now supports sizing via the `--ig-size` CSS variable.

## 0.4.0 - 2026-02-02

This release updates to `igniteui-grid-lite` version `0.4.0` with a new declarative column API.

### Added

- New `IgbGridLiteColumn` component for declarative column definition
- New `NavigateToAsync` method. Navigates to a position in the grid based on provided row index and column field.
- Updated to `igniteui-grid-lite` version `~0.4.0` with multiple bug fixes

### Changed

- **BREAKING**: Column configuration is now declarative using `<IgbGridLiteColumn>` child elements instead of the `Columns` parameter
  ```razor
  <!-- Before -->
  <IgbGridLite Data="@data" Columns="@columns" />
  @code {
    private List<IgbColumnConfiguration> columns = new()
    {
      new() { Key = "Id", HeaderText = "ID", Type = GridLiteColumnDataType.Number }
    };
  }

  <!-- After -->
  <IgbGridLite Data="@data">
      <IgbGridLiteColumn Field="Id" Header="ID" DataType="GridLiteColumnDataType.Number" />
  </IgbGridLite>
  ```
- **BREAKING**: Column property renames:
  - `Key`→`Field`
  - `Type`→`DataType`
  - `HeaderText`→`Header`
- **BREAKING**: Column sort/filter configuration simplified:
  - `Sort` object → `Sortable` (bool) and `SortingCaseSensitive` (bool)
  - `Filter` object → `Filterable` (bool) and `FilteringCaseSensitive` (bool)
- **BREAKING**: Renamed `IgbGridLiteSortConfiguration` → `IgbGridLiteSortingOptions`
- **BREAKING**: Renamed `IgbGridLiteSortExpression` → `IgbGridLiteSortingExpression`
- **BREAKING**: Grid parameter renames:
  - `SortConfiguration`→`SortingOptions`
  - `SortExpressions`→`SortingExpressions`
- **BREAKING**: `IgbGridLiteSortingOptions.Multiple` (bool) → `Mode` (enum: `GridLiteSortingMode.Single` or `GridLiteSortingMode.Multiple`)

### Removed

- **BREAKING**: `Columns` parameter and `UpdateColumnsAsync()` method - use declarative `<IgbGridLiteColumn>` elements with conditional rendering instead
- **BREAKING**: `IgbColumnSortConfiguration` and `IgbColumnFilterConfiguration` classes
- **BREAKING**: `IgbGridLiteSortingOptions.TriState` property. Tri-state sorting is always enabled
