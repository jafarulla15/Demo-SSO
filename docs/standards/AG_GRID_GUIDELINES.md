# AG Grid Guidelines (Community edition)

We use **AG Grid Community** (MIT) only. Enterprise features (Server-Side Row Model, Set Filter,
column tool panel, Excel export, row grouping, pivoting) are **not licensed**. Do not import
`ag-grid-enterprise`.

## Pattern: Infinite Row Model + server-side sort/filter

- `rowModelType="infinite"` with an `IDatasource` that calls `POST /<resource>/search`.
- Block size 100, max 20 blocks cached, 2 concurrent requests, 100 ms block-load debounce.
- **All sorting and filtering runs on the server.** The grid sends `sortModel` and `filterModel` and
  displays what comes back. `totalCount` is passed as `lastRow` so the scrollbar is exact.
- The quick-search box is *ours* (debounced 350 ms) and is sent as `quickSearch`. AG Grid's
  `quickFilterText` is client-side only and does not work with the infinite model.
- After any change outside the grid (search, create, delete), call `api.purgeInfiniteCache()`.

Community features in use: sorting (multi-sort with Ctrl/Shift), text/number/date column filters
with floating filters, column resize/reorder/pinning, tooltips, cell text selection,
Grid State API (layout persisted per browser), Theming API (`themeQuartz`), and Angular cell renderers.

## Adding a column end to end

1. **Domain/EF**: property exists on the entity. Add an index if it will be sorted or filtered often.
2. **DTO**: add it to `EventListItemDto` *and* the `ToListItem` projection in `EventService`.
3. **Whitelist** it in `EventService.Columns` with the matching type:
   ```csharp
   .Text("venue", e => e.Venue)              // text filter
   .Number("capacity", e => e.Capacity)      // number filter
   .Date("startsAt", e => e.StartsAt)        // date filter
   .Enum("status", e => e.Status)            // text filter over enum names
   ```
   The key **must equal** the Angular `field`/`colId`. Columns not in the map cannot be sorted or
   filtered (400). For display-only columns, set `sortable: false, filter: false` in Angular.
4. **TS model**: add it to `EventListItem`.
5. **ColDef**: add it with the matching filter (`agTextColumnFilter` / `agNumberColumnFilter` / `agDateColumnFilter`)
   and restrict `filterOptions` to operators the API supports (see `textFilterParams` etc.).
6. **Test**: add a case in `GridColumnMapTests`.
7. If the column order/default changes, bump `LAYOUT_STORAGE_KEY` (`-v2`) so stale saved layouts are dropped.

## Rules

- **No HTML-string cell renderers** (XSS). Use `valueFormatter` for text and Angular components for interactive cells.
- Cell renderers must handle `params.data === undefined` (rows still loading).
- Format dates and money with `Intl` in `valueFormatter`. Never change the underlying value.
- Register modules only inside the lazy feature (`ModuleRegistry.registerModules` in the component file)
  so AG Grid stays out of the initial bundle.
- Use `getRowId` (the entity id) so refreshes keep row identity.
- Do not use `rowData` with the infinite model, and never fetch "all rows" to the client.
