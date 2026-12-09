# Ignite UI Blazor Grid Lite

[![NuGet version](https://img.shields.io/nuget/v/IgniteUI.Blazor.GridLite.svg)](https://www.nuget.org/packages/IgniteUI.Blazor.GridLite)
[![NuGet downloads](https://img.shields.io/nuget/dt/IgniteUI.Blazor.GridLite.svg)](https://www.nuget.org/packages/IgniteUI.Blazor.GridLite)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Discord](https://img.shields.io/discord/836634487483269200?logo=discord&logoColor=ffffff)](https://discord.gg/39MjrTRqds)

`IgniteUI.Blazor.GridLite` is a Blazor wrapper from Infragistics around the [Ignite UI Grid Lite](https://github.com/IgniteUI/igniteui-grid-lite) web component. It provides a lightweight, MIT-licensed data grid for Blazor Server and Blazor WebAssembly applications, with column configuration via Razor components, sorting and filtering support, and four built-in themes (Material, Bootstrap, Fluent, Indigo) in light and dark variants. It targets .NET 10 and .NET 11.

This package is the Blazor wrapper for Grid Lite only. It does not include cell editing, grouping, aggregation, paging, advanced filtering, or Excel/PDF export. For those features, use the commercial [`IgniteUI.Blazor`](https://www.nuget.org/packages/IgniteUI.Blazor) package, which includes the full [Ignite UI for Blazor Data Grid](https://www.infragistics.com/products/ignite-ui-blazor/blazor/components/grids/data-grid). For the underlying web component used in non-Blazor frameworks, see [`igniteui-grid-lite`](https://github.com/IgniteUI/igniteui-grid-lite).

## Table of Contents

- [Features](#features)
- [Installation](#installation)
- [Setup](#setup)
- [Basic Usage](#basic-usage)
- [Advanced Configuration](#advanced-configuration)
- [Column Configuration Reference](#column-configuration-reference)
- [Publishing with trimming](#publishing-with-trimming)
- [AI-Assisted Development](#ai-assisted-development)
- [Building from Source](#building-from-source)
- [Demo Application](#demo-application)
- [Supply chain](#supply-chain)
- [Support](#support)
- [Contributing](#contributing)
- [License](#license)

## Features

- 🚀 Lightweight grid component built on web components
- 📊 Column configuration with custom headers
- 🔄 Sorting and filtering support
- 🎨 Multiple built-in themes (Bootstrap, Material, Fluent, Indigo) with light/dark variants
- 🔌 Easy integration with existing Blazor Server and Blazor WebAssembly applications
- 🎯 Multi-framework support (.NET 10 and 11)

## Installation

Install the NuGet package:

```bash
dotnet add package IgniteUI.Blazor.GridLite
```

## Setup

1 - Add the **IgniteUI.Blazor.Controls** namespace in the **\_Imports.razor** file:

```razor
@using IgniteUI.Blazor.Controls
```

2 - Add the Style Sheet in the appropriate location based on your project type:

```razor
<head>
       <link href="_content/IgniteUI.Blazor.GridLite/themes/light/bootstrap.css" rel="stylesheet" />
</head>
```

3 - Add the Grid Lite component to your razor page:

```razor
<IgbGridLite Data="data" AutoGenerate="true">
</IgbGridLite>

@code {
    private object[] data = new object[]
    {
        new { Name = "John", Age = 30, City = "New York" },
        new { Name = "Jane", Age = 25, City = "Los Angeles" },
        new { Name = "Bob", Age = 35, City = "Chicago" }
    };
}
```

### Include the Theme Stylesheet

Add one theme to your `App.razor`, `_Layout.cshtml`, or main layout file. Each theme is available in light and dark variants.

```html
<!-- Light themes -->

<link href="_content/IgniteUI.Blazor.GridLite/themes/light/material.css" rel="stylesheet" />

<!-- Or one of: -->
<link href="_content/IgniteUI.Blazor.GridLite/themes/light/bootstrap.css" rel="stylesheet" />
<link href="_content/IgniteUI.Blazor.GridLite/themes/light/fluent.css" rel="stylesheet" />

<link href="_content/IgniteUI.Blazor.GridLite/themes/light/indigo.css" rel="stylesheet" />

<!-- Dark variants are available under themes/dark/ with the same names -->
```

### JavaScript Module

The JavaScript bundle is automatically included via `_content` static files - no manual registration is required. The optional `api.js` module registers functions for `*Script` parameters; see [Client scripts](#client-scripts).

### Service Registration

No service registration is required. The component uses standard Blazor JSInterop and is ready to use after installing the NuGet package and including the theme stylesheet.

## Basic Usage

```razor
@using IgniteUI.Blazor.Controls

<IgbGridLite Data="@employees">
    <IgbGridLiteColumn Field="@nameof(Employee.Id)" Header="ID" DataType="GridLiteColumnDataType.Number" Width="100px" />
    <IgbGridLiteColumn Field="@nameof(Employee.Name)" Header="Employee Name" DataType="GridLiteColumnDataType.String" />
    <IgbGridLiteColumn Field="@nameof(Employee.Department)" Header="Department" DataType="GridLiteColumnDataType.String" />
    <IgbGridLiteColumn Field="@nameof(Employee.Salary)" Header="Salary" DataType="GridLiteColumnDataType.Number" Width="150px" />
</IgbGridLite>

@code {
    private List<Employee> employees = new();

    protected override void OnInitialized()
    {
        employees = GetEmployees();
    }
}
```

> **Note:** To format values such as currency or units, render the cells with a `CellTemplateScript`; see [Client scripts](#client-scripts).

## Advanced Configuration

### Initial Sort and Filter State

Configure pre-applied sorting and filtering when the grid first renders:

```razor
<IgbGridLite Data="@employees"
             SortingExpressions="@initialSort"
             FilterExpressions="@initialFilter">
    <IgbGridLiteColumn Field="@nameof(Employee.Id)" Header="ID" DataType="GridLiteColumnDataType.Number" />
    <IgbGridLiteColumn Field="@nameof(Employee.Name)" Header="Name" Sortable Filterable />
    <IgbGridLiteColumn Field="@nameof(Employee.Department)" Header="Department" Sortable Filterable />
</IgbGridLite>

@code {
    private List<IgbGridLiteSortingExpression> initialSort = new()
    {
        new() { Key = nameof(Employee.Name), Direction = GridLiteSortingDirection.Ascending }
    };

    private List<IgbGridLiteFilterExpression> initialFilter = new()
    {
        new() { Key = nameof(Employee.Department), Condition = "contains", SearchTerm = "Sales" }
    };
}
```

`Condition` is a grid-lite condition name. The names a column accepts depend on its `DataType`; a column without one counts as `String`:

| `DataType` | Condition names                                                                                                   |
| :--------- | :---------------------------------------------------------------------------------------------------------------- |
| `String`   | `contains`, `doesNotContain`, `startsWith`, `endsWith`, `equals`, `doesNotEqual`, `empty`, `notEmpty`             |
| `Number`   | `equals`, `doesNotEqual`, `greaterThan`, `lessThan`, `greaterThanOrEqual`, `lessThanOrEqual`, `empty`, `notEmpty` |
| `Boolean`  | `all`, `true`, `false`, `empty`, `notEmpty`                                                                       |

The `Boolean` conditions, `empty` and `notEmpty` take no `SearchTerm`.

### Sorting

Enable sorting on individual columns and optionally make sorting case-sensitive:

```razor
<IgbGridLiteColumn Field="@nameof(Employee.Name)"
                   Header="Name"
                   Sortable
                   Resizable />
```

### Filtering

Enable filtering with optional case-sensitivity:

```razor
<IgbGridLiteColumn Field="Department"
                   Header="Department"
                   Filterable
                   FilteringCaseSensitive="@false" />
```

### Event Handling

Handle sorting and filtering events to persist user state, log analytics, or react to grid interactions:

```razor
<IgbGridLite Data="@employees"
             Sorting="@HandleSorting"
             Sorted="@HandleSorted"
             Filtering="@HandleFiltering"
             Filtered="@HandleFiltered">
    <IgbGridLiteColumn Field="Name" Sortable Filterable />
    <IgbGridLiteColumn Field="Department" Sortable Filterable />
</IgbGridLite>

@code {
    private void HandleSorting(IgbGridLiteSortingEventArgs e)
    {
        // Raised as a sort starts in UI. A notification: can't cancel the sort,
        // which may already be applied by the time this runs. To cancel, use SortingScript.
    }

    private void HandleSorted(IgbGridLiteSortedEventArgs e)
    {
        // Fires after the sort is applied. Persist current sort state to a user profile.
        UserPreferences.LastGridSort = (e.Expression.Key, e.Expression.Direction);
    }

    private void HandleFiltering(IgbGridLiteFilteringEventArgs e)
    {
        // Raised as a filter starts in UI. A notification: can't cancel the filter,
        // which may already be applied by the time this runs. To cancel, use FilteringScript.
    }

    private void HandleFiltered(IgbGridLiteFilteredEventArgs e)
    {
        // Fires after the filter is applied. Log the filter for analytics.
        Analytics.Track("grid.filter.applied", new { e.Key, Conditions = e.State.Select(x => x.Condition) });
    }
}
```

### Client scripts

`*Script` parameters take the name of a JavaScript function that the app registers through the package's `api.js` module. The function runs in the browser, with no call to .NET.

```js
// wwwroot/grid-scripts.js, loaded with <script type="module" src="grid-scripts.js"></script>
import { registerScript, html } from './_content/IgniteUI.Blazor.GridLite/api.js';

registerScript('salaryCell', ({ value }) => html`<strong>${value.toFixed(2)} €</strong>`);
registerScript('salaryHeader', ({ column }) => html`<em>${column.header}</em>`);
registerScript('byLength', (a, b) => a.length - b.length);
registerScript('noSalarySort', (e) => {
  if (e.detail.key === 'Salary') e.preventDefault();
});
```

```razor
<IgbGridLite Data="@employees" SortingScript="noSalarySort">
    <IgbGridLiteColumn Field="@nameof(Employee.Name)" Sortable SortComparerScript="byLength" />
    <IgbGridLiteColumn Field="@nameof(Employee.Salary)" Header="Salary" DataType="GridLiteColumnDataType.Number"
                       Sortable CellTemplateScript="salaryCell" HeaderTemplateScript="salaryHeader" />
</IgbGridLite>
```

| Parameter              | On                  | The registered function                                                                                                      |
| :--------------------- | :------------------ | :--------------------------------------------------------------------------------------------------------------------------- |
| `CellTemplateScript`   | `IgbGridLiteColumn` | Gets grid-lite's cell context (`value`, `column`, `row`, `parent`) and returns the cell content.                             |
| `HeaderTemplateScript` | `IgbGridLiteColumn` | Gets grid-lite's header context (`column`, `parent`) and returns the header content.                                         |
| `SortComparerScript`   | `IgbGridLiteColumn` | `(a, b) => number`, comparing two of the column's values.                                                                    |
| `SortingScript`        | `IgbGridLite`       | Listens for the `sorting` event, before `Sorting`. `e.preventDefault()` cancels the sort; `Sorting` is still raised.         |
| `FilteringScript`      | `IgbGridLite`       | Listens for the `filtering` event, before `Filtering`. `e.preventDefault()` cancels the filter; `Filtering` is still raised. |
| `SortedScript`         | `IgbGridLite`       | Listens for the `sorted` event, before `Sorted`.                                                                             |
| `FilteredScript`       | `IgbGridLite`       | Listens for the `filtered` event, before `Filtered`.                                                                         |

- A name registered after the grid renders applies when it registers. Changing or clearing a parameter updates the grid.
- `SortingScript` and `FilteringScript` can change the operation by changing `e.detail` in place.
- `registerScript(name, func, shouldCall = false)`: with `shouldCall`, `func` is called when a parameter resolves the name, and its return value is the script. `removeScript(name)` removes a name; grids keep functions they already applied.
- `html` is lit-html's template tag, the same instance the grid renders with. Typings are at `_content/IgniteUI.Blazor.GridLite/api.d.ts`.
- Importing `api.js` does not load the grid. Its registry lives on `globalThis` and is shared with the `api.js` of other Ignite UI for Blazor packages that use it.
- Script names select application code: keep them static, never bound from user input.

### Icons

`api.js` also exports `registerIcon`, `registerIconFromText` and `setIconRef` from Ignite UI Web Components. The icon registry is global, so they apply to every Ignite UI icon on the page, the grid's own included.

```js
import { registerIconFromText } from './_content/IgniteUI.Blazor.GridLite/api.js';

registerIconFromText('star', '<svg viewBox="0 0 24 24">...</svg>', 'app');
```

### Theme

`api.js` also exports `configureTheme` from Ignite UI Web Components. It sets the theme and variant whose structural styles every Ignite UI component on the page uses; call it when the app swaps the theme stylesheet at runtime.

```js
import { configureTheme } from './_content/IgniteUI.Blazor.GridLite/api.js';

configureTheme('material', 'dark');
```

## Column Configuration Reference

The `IgbGridLiteColumn` component supports the following properties:

| Property                 | Type                     | Description                                                            |
| :----------------------- | :----------------------- | :--------------------------------------------------------------------- |
| `Field`                  | `string`                 | The model property to bind to. Use `nameof()` for compile-time safety. |
| `Header`                 | `string`                 | Column header display text.                                            |
| `Width`                  | `string`                 | Column width as a CSS value (e.g., `"100px"`, `"20%"`, `"auto"`).      |
| `DataType`               | `GridLiteColumnDataType` | One of `String`, `Number` or `Boolean`.                                |
| `Hidden`                 | `bool`                   | Hides the column when `true`.                                          |
| `Resizable`              | `bool`                   | Allows the user to resize the column.                                  |
| `Sortable`               | `bool`                   | Enables sorting on the column.                                         |
| `SortingCaseSensitive`   | `bool`                   | When `true`, sort comparisons are case-sensitive.                      |
| `Filterable`             | `bool`                   | Enables filtering on the column.                                       |
| `FilteringCaseSensitive` | `bool`                   | When `true`, filter comparisons are case-sensitive.                    |
| `CellTemplateScript`     | `string`                 | Renders the cells; see [Client scripts](#client-scripts).              |
| `HeaderTemplateScript`   | `string`                 | Renders the header; see [Client scripts](#client-scripts).             |
| `SortComparerScript`     | `string`                 | Compares values when sorting; see [Client scripts](#client-scripts).   |

## Publishing with trimming

The library is trim-compatible. With Blazor WebAssembly's default `TrimMode=partial` nothing is needed. With `TrimMode=full`, the grid keeps the public properties of its item type automatically, while complex types nested in the item type have to be preserved by the app. See [docs/TRIMMING.md](docs/TRIMMING.md) for the details, including components that wrap the grid with their own generic parameter.

## AI-Assisted Development

Ignite UI ships an AI toolchain that grounds AI coding assistants (GitHub Copilot, Cursor, Windsurf, Claude Desktop, Claude Code, JetBrains AI Assistant) in correct component APIs and theming patterns. For Blazor today, the toolchain provides:

- **Ignite UI Theming MCP** (`igniteui-theming`) - palettes, design tokens, and component theming via MCP. Works with all four built-in themes.
- **MAKER Framework** (`@igniteui/maker-mcp`, optional, advanced) - multi-agent orchestration for long-horizon tasks.

Agent Skills and the Ignite UI CLI MCP do not currently support Blazor and are roadmapped for a future release. To use the available Theming MCP today, add the following block to your AI client configuration:

**VS Code (`.vscode/mcp.json`):**

```json
{
  "servers": {
    "igniteui-theming": {
      "command": "npx",
      "args": ["-y", "igniteui-theming", "igniteui-theming-mcp"]
    }
  }
}
```

**Cursor, Claude Desktop, Claude Code, JetBrains, and other MCP clients (`mcpServers` block):**

```json
{
  "mcpServers": {
    "igniteui-theming": {
      "command": "npx",
      "args": ["-y", "igniteui-theming", "igniteui-theming-mcp"]
    }
  }
}
```

For the full setup guide and configuration options, see the [Ignite UI Theming MCP documentation](https://www.infragistics.com/products/ignite-ui-blazor/blazor/components/ai/theming-mcp).

## Building from Source

### Prerequisites

- .NET SDK 11.0.100 or later in the 11.0.x band (pinned by `global.json`; it builds both target frameworks, and the .NET 10 runtime is only needed to run the tests on `net10.0`).
- Node.js 22.12 or later (required by the Vite build of the JavaScript bundle).

### Build

```bash
npm ci
npm run build
dotnet build
```

`npm run build` at the repository root produces the JavaScript bundle and the theme CSS under `wwwroot`, plus `THIRD-PARTY-LICENSES.md`. The .NET build does not run it, so run it again after changing the JavaScript side or the npm dependencies. The library packs on every build, and the pack fails while `THIRD-PARTY-LICENSES.md` is missing.

For debugging, `npm run build:dev` builds the bundle unminified and with a source map; the next `npm run build` removes the map again.

### Tests

Unit tests (xUnit + bUnit, run against net10.0 and net11.0) and browser integration tests (NUnit + Playwright against the `tests/IgniteUI.Blazor.GridLite.TestBed` app, plus the `TrimmedPublish` checks against the trimmed smoke app, which must be published per TFM first):

```bash
dotnet build -c Release
dotnet test tests/IgniteUI.Blazor.GridLite.Tests --settings .runsettings --no-build -c Release
dotnet publish tests/IgniteUI.Blazor.GridLite.PublishSmoke -c Release -f net10.0
dotnet publish tests/IgniteUI.Blazor.GridLite.PublishSmoke -c Release -f net11.0
pwsh tests/IgniteUI.Blazor.GridLite.IntegrationTests/bin/Release/net11.0/playwright.ps1 install
dotnet test tests/IgniteUI.Blazor.GridLite.IntegrationTests --settings .runsettings --no-build -c Release
```

### Formatting

Run `npm ci` once at the repository root: it installs the JS toolchain (Vite, Prettier) and activates the pre-commit hook that formats staged JS/JSON/YAML/CSS files. C# whitespace is formatted with

```bash
dotnet format whitespace . --folder --exclude node_modules
```

Only this folder-mode whitespace command is safe here — the full `dotnet format` (and its `style`/`analyzers` verbs) corrupts multi-targeted projects by writing conflict markers into sources ([dotnet/format#1634](https://github.com/dotnet/format/issues/1634)). Both checks run in CI.

## Demo Application

A demo application is available in [`demo/GridLite.DemoApp/`](demo/GridLite.DemoApp/) showcasing the supported grid features and configurations.

## Supply chain

Every release publishes an SPDX 2.2 SBOM, an SPDX 3.0 SBOM, and a CycloneDX SBOM covering both the NuGet and the npm dependencies the package ships, together with three Sigstore attestations — build provenance, the SPDX SBOM, and the CycloneDX SBOM — each bound to the SHA-256 digest of the signed package that was pushed to NuGet.org. They are attached to the corresponding [GitHub release](https://github.com/IgniteUI/IgniteUI.Blazor.GridLite/releases) alongside the package and its checksum. To verify the package downloaded from the GitHub release:

```bash
gh attestation verify IgniteUI.Blazor.GridLite.<version>.nupkg -R IgniteUI/IgniteUI.Blazor.GridLite
```

The two SBOM attestations carry distinct predicate types, so either can be requested on its own:

```bash
gh attestation verify IgniteUI.Blazor.GridLite.<version>.nupkg -R IgniteUI/IgniteUI.Blazor.GridLite --predicate-type https://spdx.dev/Document
gh attestation verify IgniteUI.Blazor.GridLite.<version>.nupkg -R IgniteUI/IgniteUI.Blazor.GridLite --predicate-type https://cyclonedx.org/bom
```

The package's signatures can be checked on either copy, from the GitHub release or from NuGet.org:

```bash
dotnet nuget verify IgniteUI.Blazor.GridLite.<version>.nupkg
```

A copy from NuGet.org also carries NuGet.org's repository signature, which this checks as well. That signature changes the file's digest, so the attestations match only the package from the GitHub release.

The package itself contains `THIRD-PARTY-LICENSES.md`, with the license texts of the JavaScript dependencies bundled into the grid's script.

## Support

### Community Support

- [GitHub Issues](https://github.com/IgniteUI/IgniteUI.Blazor.GridLite/issues) - bug reports and feature requests.
- [Infragistics Discord](https://discord.gg/39MjrTRqds) - real-time discussion.
- [Stack Overflow](https://stackoverflow.com/questions/tagged/igniteui) - tag `igniteui`.

### Commercial Support

For 24/5 developer support, an SLA, and access to the full [Ignite UI for Blazor](https://www.infragistics.com/products/ignite-ui-blazor) suite (commercial Data Grid, Tree Grid, Hierarchical Grid, Pivot Grid, charts, gauges, maps, Dock Manager, Spreadsheet, Excel library):

- [Infragistics Support](https://www.infragistics.com/support)
- [Ignite UI for Blazor product page](https://www.infragistics.com/products/ignite-ui-blazor)
- [Pricing and license options](https://www.infragistics.com/how-to-buy/product-pricing#developers)

## Contributing

Contributions are welcome. See the [Contribution Guide](.github/CONTRIBUTING.md) for:

- Development workflow.
- Coding standards.
- Pull request submission.

To contribute:

1. Fork the repository.
2. Create a feature branch: `git checkout -b feature/your-feature`.
3. Commit your changes: `git commit -m 'Add your feature'`.
4. Push the branch: `git push origin feature/your-feature`.
5. Open a Pull Request.

## License

This project is MIT-licensed. See [LICENSE](LICENSE) for details.

© Copyright 2026 INFRAGISTICS. All Rights Reserved.

For the commercial Ignite UI for Blazor product, see the [Infragistics Licensing page](https://www.infragistics.com/legal/license).

---

**Built by [Infragistics](https://www.infragistics.com/)**
