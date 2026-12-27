# Sergin.SharedKernel.Presentation.Blazor

The shared Blazor kit: dispatch, form validation, the shell, page parts, views, trees, generated aggregate views, the task UI and the app bar panel. Registered as a unit by `AddSerginBlazorKit()`.

How modules use it: the host repo's `docs/architecture/blazor-ui.md`.

## Dispatch (`Dispatching/`)

`ISerginDispatcher` / `ScopedSerginDispatcher`. Blazor-only: WebApi endpoints use `ISender`.

- Each send opens a new scope from the **root** provider and resolves `ISender` there. Reason: a circuit scope lives as long as the tab; one `DbContext` for that long breaks.
- **Registered scoped, not singleton.** The root-provider scope has no `HttpContext` or auth state, so the dispatcher copies the caller's `IUserContext` (through `UserContextAccessor`), current scope and expected version into it. A singleton would lose the user and every check would fail. `DispatcherUserContextTests` guards this.
- `SendAsync(request)`, `SendVersionedAsync(request, expected?)` (returns `Versioned<T>`; a success with no version is `VersionErrors.NotPublished`), `StartTaskAsync(template, targets)`.
- It does no permission check and no local/remote branch. The pipeline does both.

## Form validation (`Validation/`)

`ISerginFormValidator` / `ScopedSerginFormValidator`, scoped like the dispatcher.

- Runs the pipeline's own `IValidator<TRequest>` for **one property** (`IncludeProperties`) in a new scope.
- A page writes `validation = FormValidator.RulesFor(ToCommand);` and binds it to `<MudForm Validation>`. `RulesFor` ignores MudForm's model and builds the command from `ToCommand()`.
- Matching uses each rule's effective property name. A `.Value` rule without `OverridePropertyName` goes quiet in the form (the pipeline still refuses on submit).

## Errors

`IUiErrorPresenter` / `MudUiErrorPresenter`, over `SerginProblemFactory`:

- `Notify(error)` / `Notify(errors)`: snackbars (one per error).
- `Present(error)`: a `SerginProblem` for `SerginProblemPanel`.

## Shell

- `SerginMainLayout`: app bar (title from `Sergin:ApplicationName`, scope picker, app bar panel, language switcher, user, sign-out POST form), drawer, banner slot, breadcrumb outlet, body. Its `<PageTitle>` is only a fallback: each page's own title wins.
- **Theme**: the host sets it with `services.Configure<SerginThemeOptions>(...)`: a `CreateTheme` factory (one theme per circuit, because the Development theme manager edits it in place), a `Version`, the app bar and drawer elevations. No configuration keeps MudBlazor's theme.
  - The browser stores the theme with its version (`sergin.ui.theme`). A stored theme of another version is dropped on load and only its light/dark choice is kept, so a new default reaches every user. Bump `Version` when the theme changes.
- `SerginNavMenu`: home entry plus one collapsible group per distinct `SerginNavGroup` (value equality), ordered by `Order` then title.
  - Captions per module show only when two or more modules in a group have visible entries.
  - The current page's group opens on navigation; a group the user opened stays open; an empty group is not rendered.
  - An entry whose permission the user holds on no scope is hidden (presentation only; the handler still enforces).
  - Home uses `NavLinkMatch.All`. Under the default `Prefix`, `/` would be active on every page.
- `SerginUiModuleCatalog`: routable assemblies (the shell's included), nav sections, shell entries (`SerginShellNavEntry`, for pages that belong to no module), app bar and banner components, panel sections. Refuses a non-component type at construction.
- `SerginNavGroups.Administration`: the group UserAccess, Settings and Notifications share (Order 200).
- **Home slot**: `SerginHomePage` owns `@page "/"` and renders `SerginHome.ComponentType`. A host picks it with `UseComponent<T>()` (`IComponent, new()`: Blazor creates components with `Activator`). **A host must not declare `@page "/"`.** `UseNavItem` takes no href: the path is fixed.
- **Shell routes** are `/` or `/sys/...` only.

### Breadcrumbs (`Navigation/`)

- A page or view declares `Trail`, its steps below home. `SerginBreadcrumb.Of(navItem)` for a section step; `SerginBreadcrumb.Data(value, href)` for user data.
- The strip reaches the layout through a Blazor section (`SectionContent` / `SectionOutlet`, id `SerginBreadcrumbs.SectionId`), like `PageTitle`. It prerenders and empties on the home page.
- The component adds the home step (unless `WithoutNavItem()`) and the module group step.
- **The last step is disabled and its href dropped.** MudBlazor keeps a disabled item's href, so disabling alone would link to itself.

### Scope picker

- `SerginScopePicker` in the app bar lists the scopes `IScopeDirectory` returns (every live scope an active grant reaches).
- `SerginScopeSession` (per circuit): the layout awaits `InitializeAsync` and renders only after it, moving to the home scope (shallowest listed) when the current one is not listed. After first render it restores the stored pick (`sergin.ui.scope`, keyed by user).
- A pick bumps a `@key` on picker, drawer and body, so all reload in the new scope.

### Culture

- `SerginLanguageSwitcher`: a plain GET form to `/culture/set` with `redirectUri`. Works before the circuit connects. A change reloads the page (the culture is fixed per circuit).
- `SerginCultureProvider` accepts a published language, or a draft when `IDraftLanguagePreviewPolicy` allows. A store failure logs and falls back to the default culture.
- Right-to-left: `SerginDocumentCulture` feeds `<html lang dir>`; `MudRTLProvider` wraps the overlay providers too.
- `SerginMudLocalizer` answers MudBlazor's own strings from `MudBlazorTexts`.
- `IUiTimeZoneStore` / `BrowserTimeZoneStore`: the browser's zone per circuit; `Sergin:TimeZone` is the fallback.

## Page parts

One folder and namespace per meaning. None is a routable page.

- `Headers/`: `SerginPageHeader` (trail plus icon buttons; below md they fold into a "Page actions" menu by CSS), `SerginBreadcrumbs` (a header with no icons), `SerginReloadButton`, `SerginCopyLinkButton`, `SerginHelpButton`, `SerginInfoButton` + `SerginInfoDialog` (scope, version, audit stamps; names via `IUserDirectory`; `SystemActor.Id` shows as "System").
- `Actions/`: `SerginPageAction`, `SerginActionBar`, `SerginActionMenu`, `SerginActionIconButton`, `SerginSplitButton`. An action whose permission the user lacks is hidden (`SerginActionVisibility`).
- `Overviews/`: `SerginOverviewCard` in `SerginOverviewCards`.
- `Lists/`: `SerginAggregateList<TItem>` (server paging, search, sort labels, filter panel and chips, row commands; sent as `Term`, `Sorting`, `Filtering`), `SerginEntityList<TItem>`, `SerginSelectionBar`, `SerginBulk.RunAsync` (one command per item; no bulk command on the server), `SerginBulkOutcome.Report`.
- `Details/`: `SerginDetailFields`, `SerginDetailField`.
- `Dialogs/`: `ConfirmDeleteAsync`, `ShowInfoAsync`.
- `SerginAggregatePage` and `SerginEntityListSection` are no longer used by any page. Use the view types.

## Views (`Views/`)

A routable page hosts a view; the view owns the content.

- `SerginPageLayout` (a layout inside `SerginMainLayout`) cascades a `SerginViewHost`. Kinds: `Page`, `Embedded`, `Pane` (inside a tree). `Unhosted` is a view's default.
- `SerginView`: `Title`, `Trail`, `HeaderActions`, `Problem`, `Ready`, overview, actions, `Count`, `Collapsed`, body. On a page it writes the title and header into the layout; embedded it is an outlined, titled, collapsible section. It re-cascades `Embedded` to its body.
- Typed wrappers: `SerginAggregateListView`, `SerginAggregateDetailView`, `SerginEntityListView`, `SerginEntityDetailView`, `SerginFormView` (owns the `MudForm`: splatted `onsubmit` `EventCallback`, `SuppressImplicitSubmission="false"`, `ValidateAsync` before submit).
- A view never navigates itself: `Host.LeaveAsync(href)`. After a write that keeps it open: `Host.ChangedAsync()`.
- In a `Pane`, a view writes its buttons into `SerginHeaderSlot` and renders no title or trail.

## Trees (`Trees/`)

- `SerginTree` is what a module's tree **layout** renders around `@Body`. It owns the page title and the one header (its trail, then the selected node's path; its buttons, then the view's).
- Blazor keeps a layout between pages that share it, so the tree keeps its state.
- **The route is the selection.** A click navigates to `NodeHref`. Pages name their node with `SerginTreeSelect` (generated views do it themselves). Only the owning marker's release clears, so navigation hands it over.
- `SerginTreeGroup<TNode>`: one or more per tree (several = an accordion).
- `SerginAggregateTree<TNode>`: one self-referencing aggregate, flat `Load`, built-in node menu.
- Rows are a recursive `SerginTreeBranch`, not `MudTreeView` (label selects, chevron expands, lazy levels, filter, keyboard).
- Panel width, hidden state and last group persist in `localStorage` (`sergin.tree.{LayoutKey}`).

## Generated aggregate views (`Aggregates/`)

A page is generated from the aggregate's command types plus its `IAggregateViewConfiguration<TRoot>` (in the module's RCL). Every aggregate uses them. Namespaces: `.Configuration` (builders), `.Model`, `.Runtime` (compiled send and construction), `.Views`.

- **A configuration is required.** `AggregateViewRegistry.For<TRoot>()` refuses a root without one. An empty `Configure` is fine when the types imply everything.
- Views: `SerginGeneratedListView`, `SerginGeneratedDetailView`, `SerginGeneratedFormView`, child views, `SerginGeneratedTree`, `SerginGeneratedTreePrompt`, `SerginGeneratedTaskFormView`.
- A routable page is `@page`, `@layout SerginPageLayout` and one generated view.
- Commands become actions by role: create and update link to forms; delete is confirmed; a transition is a button; a set-property shows in its edit mode; a move is a Secondary detail action.
- A version-guarded write and the load of a `Versioned()` root use `SendVersionedAsync`. Other roots use `SendAsync`.
- The registry compiles invokers once at start. Nothing on the send path reflects.

### What a configuration declares

Only what the types cannot imply:

| Builder | Purpose |
|---|---|
| `Title`, `Routes(list, detail, new, edit)` | Routes still start with `/{schema}/`. `list` optional. |
| `Command<T>()` | label, icon, success text, `ConfirmDelete`, `Confirm(title, text, label?)`, `Edit(mode)`, `AppliesWhen`, `DisabledWhen`, `Kind`, `PageRoute` (task) |
| `Detail<TResponse>` | title field, `Field(...).Link(...)`, `.Shown()`, `.Hidden()`, `.WhenEmpty(text)`, `Label`, `Format` |
| `List<TItem>` | title field, `Filter(fieldId, component)`, search placeholder |
| `Form<TCommand>` | title, `ChildPicker`, `Parent(x => x.OwnerId)`, `Field(x).Label(...)` / `.Component<T>()` |
| `Child<T>(...)` | a child entity: `Named` (required), routes, commands, list, detail; or `Section<TComponent>()` |
| `BelongsTo<TParent, TResponse>(id, name)` | a record under a parent (role under scope) |
| `ListUnder<TParent>(route)` | a list whose query is `IUnderParent` |
| `DetailUnderParent((parentId, id) => route)` | a detail page under its parent's route |
| `Tree<TItem>(...)` | tree titles, icons, texts |
| `Link(label, icon, href)` | a link action |
| `Slot<T>(SerginViewSlot.…)` | overview, summary, list body, detail entities |

### Behaviour worth knowing

- **Edit modes** for a root set-property `(Id, value)`: `Dialog` (default, Secondary action), `Inline` (select or switch for a choice; an edit card for other values), `Page` refused on a root. A child's set-property is `Page` only.
- **Reverse pairs**: `AppliesWhen<TRecord>` on one command of an `IReverseOf` pair; the partner applies on the negation. Neither is offered where the record is not a `TRecord` (list rows).
- **Deletes that ask for values** (constructor `(Id, values…)`): only on the detail bar, never on a row or in bulk.
- **Children** are written at the root's version.
- `AggregateViewContext.Generation` is bumped by Reload and by every successful write that keeps the view open.
- **Initial filters**: `SerginGeneratedListView.InitialFilters` (`IReadOnlyList<InitialListFilter(FieldId, Value, Label)>`) opens a list already filtered, for a page that links to a filtered list. They are seeded once into `GeneratedFilterState` before the first load (`Seed`), and the list body turns on `ApplyFiltersAtStart` so the first load sends them. The chip shows `Label` until the field's value changes. An undeclared field, or an Identifier value that is not a Guid, is ignored. Without the parameter nothing changes.
- **Customization rungs**: (1) configuration; (2) a component for a filter, slot or form field; (3) a hand-written page using the same parts.

### Guard

`AggregateViewGuard` refuses many mistakes at start, each naming the configuration. `AggregateViewGuardTests` in the host is the full list; do not rely on memory. Common ones: a route no page declares; a command of another root; a transition with no label; a child route missing an id; a field override on an unknown property; a confirm on a command that is never asked; a Page-mode task with no `PageRoute`; a hidden task with no label (the task pages name its runs by it, else by the root's singular); a `BelongsTo` beside `ListUnder`.

**Hazard**: the registry reads every typed record in Contracts assemblies. A test-only request naming a real root (Device, Manufacturer…) can fail the real host's start. Give test types test-only roots.

## Task UI (`Tasks/`)

Where generated views put a task:

- **Record task**: a detail action and a list row action. Bulk when `ISelectable` (one run, one item per row). No confirm, no version.
- **Collection task**: a split button in the list header, over the current scope.
- For a `Manage` holder, the split button adds "Schedule…" (only if `Schedulable()`) and "View schedules ({Count})" or "Schedules". Offered on every task: a schedule saved before the task lost `Schedulable()` must stay pausable and deletable.
- A spinner shows on the action while its run is going (`ActivityPanelState`). The action stays clickable.
- The spinner never changes a button's size: it takes the icon's place, or covers the label when there is no icon. For any other button that can be busy, wrap its content in `SerginBusyContent`.
- Success text: "Started. It keeps running in the background." with a Show action.

**Argument forms** (`Command<T>().Edit(mode)`):

- No shown argument: starts on click.
- `Dialog` (default): `TaskFormDialog`.
- `Page`: a three-line module page at `PageRoute(...)` hosting `SerginGeneratedTaskFormView`.
- `Inline`: `GeneratedTaskSection` inside the host view.
- A bulk start and a list row start always use the dialog.

**Schedules**: `SerginTaskSchedulesSection` (Run now, Pause/Resume, Edit, Delete, runs; polls every 2 s while a run is Running) and `SerginScheduleDialog` (cron picker with presets, zone, next times; the task's argument fields). Both need an engine registered (the stand-in counts). When the engine does not fire triggers, both say so.

**Task runs page** (`/sys/tasks/runs`, `SerginTaskRunsPage`): module selector, filter panel open with Status = Running applied, columns Module / Aggregate / Task / Records / Started by / Started / Status / Cancel. Polls every 5 s while a run is listed or the Running filter is on. Requires `permission.sys.tasks.manage`. Shell entry `SerginTaskNavigation.Entry`, shown only when a module opted into tasks.

## App bar panel (`Layout/SerginAppBarPanel`)

One icon button with two dots: green while a run is unfinished; attention when a section reports it.

- Not prerendered. Renders nothing for an anonymous viewer or after a failed load.
- Loads the user's activity after first render, reloads on `IRunNotifier` changes (at most once a second, single-flight), polls every 5 s while a run is unfinished.
- The modal shows the **Running** block, then each module's section in `Order`. Finished and Clear exist only when no section sets `RecordsFinishedRuns`.
- A section: `SerginAppBarPanelSection(Heading, Icon, Order, Watcher, Body, Actions?, RecordsFinishedRuns)`. The watcher is always mounted; the body only while open. `SerginAppBarPanelSectionContext`: `ReportAsync`, `HideAsync`, `CloseAsync`, `IsOpen`.
- A run that finishes between two loads raises one snackbar.

## Shell slots

`ISerginWebUiModule.AppBarComponents` (after the panel) and `PageBannerComponents` (above the breadcrumbs). Each type must be a non-abstract `IComponent` with a parameterless constructor.
