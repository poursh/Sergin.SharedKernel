using Sergin.SharedKernel.Application.Securities.Users;

namespace Sergin.SharedKernel.Presentation.Blazor.Localizations;

/// <summary>
/// The Blazor shell's own words — layout, navigation, page types, lists, trees, dialogs and the welcome page — under
/// <c>common.&lt;part&gt;.*</c>. The verbs its buttons carry are <see cref="CommonTexts"/>'.
/// </summary>
public static class ShellTexts
{
    private static readonly TextCategory common = TextCategory.Create("Common");

    /// <summary>The app bar and the drawer.</summary>
    public static class Layout
    {
        private static readonly TextCategory category = common.Child("Layout");

        public static TextDefinition SignOut { get; } = category.Text("SignOut", "Sign out");

        public static TextDefinition SwitchToLightMode { get; } = category.Text("SwitchToLightMode", "Switch to light mode");

        public static TextDefinition SwitchToDarkMode { get; } = category.Text("SwitchToDarkMode", "Switch to dark mode");
    }

    /// <summary>The home entry, the page header and the action menus.</summary>
    public static class Navigation
    {
        private static readonly TextCategory category = common.Child("Navigation");

        public static TextDefinition Home { get; } = category.Text("Home", "Home");

        public static TextDefinition AdministrationGroup { get; } = category.Text("AdministrationGroup", "Administration");

        public static TextDefinition PageActions { get; } = category.Text("PageActions", "Page actions");

        public static TextDefinition Actions { get; } = category.Text("Actions", "Actions");
    }

    /// <summary>
    /// The generated views' default action words, beside the shared verbs of <see cref="CommonTexts"/> under the same
    /// <c>common.actions.*</c> category. Not named <c>Actions</c>: <see cref="Navigation.Actions"/> would shadow it.
    /// </summary>
    public static class CommandActions
    {
        private static readonly TextCategory category = common.Child("Actions");

        /// <summary>The split button's drop-down toggle (its accessible name).</summary>
        public static TextDefinition More { get; } = category.Text("More", "More actions");

        /// <summary>A generated delete's confirm; <c>{Name}</c> is the record's display field.</summary>
        public static TextDefinition DeleteConfirm { get; } =
            category.Text("DeleteConfirm", "Delete {Name}? It disappears from every list and page.");

        /// <summary>A generated bulk delete's confirm; <c>{Count}</c> is the number of selected rows.</summary>
        public static TextDefinition DeleteManyConfirm { get; } =
            category.Text("DeleteManyConfirm", "Delete {Count} selected records? They disappear from every list and page.");

        /// <summary>What a generated bulk command reports; <c>{Count}</c> is the number of rows it ran on.</summary>
        public static TextDefinition BulkDone { get; } =
            category.Text("BulkDone", "Done for {Count} records.", "Reported after a bulk action; {Count} is the number of records it ran on.");

        /// <summary>What a generated view reports after starting a task on one record.</summary>
        public static TextDefinition TaskStarted { get; } =
            category.Text("TaskStarted", "Started. It keeps running in the background.");

        /// <summary>What a generated list reports after starting a task on its selected rows; <c>{Count}</c> is their number.</summary>
        public static TextDefinition TaskStartedMany { get; } =
            category.Text("TaskStartedMany", "Started for {Count} records. It keeps running in the background.");

        /// <summary>What a start over several records reports when some were busy with the task and were skipped.</summary>
        public static TextDefinition TaskStartedSkipped { get; } =
            category.Text("TaskStartedSkipped", "Started for {Started} records. {Skipped} skipped: already running.");
    }

    /// <summary>The generated create and edit forms' default words.</summary>
    public static class Forms
    {
        private static readonly TextCategory category = common.Child("Forms");

        /// <summary>A generated create form's default title; <c>{Name}</c> is the root's name.</summary>
        public static TextDefinition NewTitle { get; } =
            category.Text("NewTitle", "New {Name}", "A generated create form's title; {Name} is the record type's name, such as Device.");

        /// <summary>A generated edit form's default title; <c>{Name}</c> is the root's name.</summary>
        public static TextDefinition EditTitle { get; } =
            category.Text("EditTitle", "Edit {Name}", "A generated edit form's title; {Name} is the record type's name, such as Device.");

        /// <summary>A generated child picker's placeholder while no parent is chosen; <c>{Parent}</c> is the parent select's label.</summary>
        public static TextDefinition SelectParentFirst { get; } =
            category.Text("SelectParentFirst", "Select {Parent} first", "Shown in a picker disabled until {Parent}, another field's label, is chosen.");
    }

    /// <summary>What a generated view shows for a bool that declares no texts of its own.</summary>
    public static class Values
    {
        private static readonly TextCategory category = common.Child("Values");

        public static TextDefinition Yes { get; } = category.Text("Yes", "Yes");

        public static TextDefinition No { get; } = category.Text("No", "No");
    }

    /// <summary>The default home slot.</summary>
    public static class Welcome
    {
        private static readonly TextCategory category = common.Child("Welcome");

        public static TextDefinition Prompt { get; } = category.Text("Prompt", "Choose a section from the menu to get started.");
    }

    /// <summary>The page types' frame: the overview and the header's link button.</summary>
    public static class Pages
    {
        private static readonly TextCategory category = common.Child("Pages");

        public static TextDefinition Overview { get; } = category.Text("Overview", "Overview");

        public static TextDefinition LinkCopied { get; } = category.Text("LinkCopied", "Link copied");

        public static TextDefinition CopyRefused { get; } = category.Text("CopyRefused", "The browser did not allow copying the link.");

        /// <summary>The line a detail panel that threw is replaced by, so the rest of the page stays.</summary>
        public static TextDefinition PanelFailed { get; } = category.Text("PanelFailed", "This part of the page could not be loaded.");
    }

    /// <summary>The aggregate and entity lists: search, filters, empty states, selection.</summary>
    public static class Lists
    {
        private static readonly TextCategory category = common.Child("Lists");

        public static TextDefinition QuickSearch { get; } = category.Text("QuickSearch", "Quick search");

        public static TextDefinition QuickSearchPlaceholder { get; } = category.Text("QuickSearchPlaceholder", "Quick search…");

        public static TextDefinition AdvancedFilter { get; } = category.Text("AdvancedFilter", "Advanced filter");

        public static TextDefinition FilteredBy { get; } = category.Text("FilteredBy", "Filtered by");

        public static TextDefinition Search { get; } = category.Text("Search", "Search");

        public static TextDefinition NothingHereYet { get; } = category.Text("NothingHereYet", "Nothing here yet.");

        public static TextDefinition NothingMatchesFilters { get; } = category.Text("NothingMatchesFilters", "Nothing matches these filters.");

        public static TextDefinition NothingMatchesSearch { get; } = category.Text("NothingMatchesSearch", "Nothing matches this search.");

        public static TextDefinition Selection { get; } = category.Text("Selection", "Selection");

        /// <summary>An applied filter's chip: the field's label, then the chosen value.</summary>
        public static TextDefinition FilterChip { get; } =
            category.Text("FilterChip", "{Field}: {Value}", "An applied filter: the field's label, then the chosen value.");

        /// <summary>A date-range filter's chosen days; an open end shows as an ellipsis.</summary>
        public static TextDefinition DateRange { get; } = category.Text("DateRange", "{From} – {To}", "A date-range filter's chosen days.");

        public static TextDefinition Selected { get; } =
            category.Text("Selected", "selected", "Follows the number of selected rows, which is shown in bold before it.");
    }

    /// <summary>The information dialog: scope, version and audit of one record.</summary>
    public static class Information
    {
        private static readonly TextCategory category = common.Child("Information");

        public static TextDefinition Scope { get; } = category.Text("Scope", "Scope");

        public static TextDefinition Global { get; } = category.Text("Global", "Global");

        public static TextDefinition NoScope { get; } = category.Text("NoScope", "This record belongs to no scope.");

        public static TextDefinition Version { get; } = category.Text("Version", "Version");

        public static TextDefinition VersionHint { get; } = category.Text("VersionHint", "Edits and deletes are checked against this version.");

        public static TextDefinition Audit { get; } = category.Text("Audit", "Audit");

        public static TextDefinition Created { get; } = category.Text("Created", "Created");

        public static TextDefinition Modified { get; } = category.Text("Modified", "Modified");

        public static TextDefinition By { get; } = category.Text("By", "by", "Between a time and the name of who made the change.");

        public static TextDefinition Never { get; } = category.Text("Never", "Never");

        public static TextDefinition SystemActorName { get; } = category.Text("System", SystemActor.DisplayName);
    }

    /// <summary>The scope picker in the app bar and its dialog.</summary>
    public static class Scopes
    {
        private static readonly TextCategory category = common.Child("Scopes");

        public static TextDefinition Scope { get; } = category.Text("Scope", "Scope");

        public static TextDefinition NoScope { get; } = category.Text("NoScope", "No scope");

        public static TextDefinition NoScopeToWorkIn { get; } = category.Text("NoScopeToWorkIn", "You have no scope to work in.");

        public static TextDefinition SearchScopes { get; } = category.Text("SearchScopes", "Search scopes");

        public static TextDefinition NoScopeMatches { get; } = category.Text("NoScopeMatches", "No scope matches.");
    }

    /// <summary>The tree layout: its rail, panel, filter and node menu.</summary>
    public static class Trees
    {
        private static readonly TextCategory category = common.Child("Trees");

        public static TextDefinition ShowTree { get; } = category.Text("ShowTree", "Show tree");

        public static TextDefinition HideTree { get; } = category.Text("HideTree", "Hide tree");

        public static TextDefinition ResizeTree { get; } = category.Text("ResizeTree", "Resize tree");

        public static TextDefinition FilterPlaceholder { get; } = category.Text("FilterPlaceholder", "Filter tree…");

        public static TextDefinition OneMatch { get; } = category.Text("OneMatch", "1 match");

        public static TextDefinition Matches { get; } = category.Text("Matches", "{Count} matches");

        public static TextDefinition DeleteConfirm { get; } =
            category.Text("DeleteConfirm", "Delete {Name}? It disappears from every list and page.");

        public static TextDefinition SelectPrompt { get; } = category.Text("SelectPrompt", "Select an item");

        public static TextDefinition NothingToShow { get; } = category.Text("NothingToShow", "Nothing to show.");

        public static TextDefinition Children { get; } = category.Text("Children", "Children");

        public static TextDefinition NoChildren { get; } = category.Text("NoChildren", "None.");
    }
}
