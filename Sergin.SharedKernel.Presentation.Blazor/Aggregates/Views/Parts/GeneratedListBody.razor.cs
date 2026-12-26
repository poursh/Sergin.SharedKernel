using Microsoft.AspNetCore.Components;
using MudBlazor;
using Sergin.SharedKernel.Application.Tasks;
using Sergin.SharedKernel.Application.Tasks.Commands;
using Sergin.SharedKernel.Application.Securities.Authorization;
using Sergin.SharedKernel.Domain;
using Sergin.SharedKernel.Domain.Tasks;
using Sergin.SharedKernel.Domain.Securities;
using Sergin.SharedKernel.Presentation.Blazor.Dispatching;
using Sergin.SharedKernel.Presentation.Blazor.Errors;
using Sergin.SharedKernel.Presentation.Blazor.Tasks;
using Sergin.SharedKernel.Presentation.Localizations;
using Sergin.SharedKernel.Presentation.Blazor.Actions;
using Sergin.SharedKernel.Presentation.Blazor.Lists;
using Sergin.SharedKernel.Presentation.Blazor.TimeZones;
using Sergin.SharedKernel.Presentation.Blazor.Dialogs;

namespace Sergin.SharedKernel.Presentation.Blazor.Aggregates.Views.Parts;

/// <summary>The command roles a generated list row offers: as icons, and in its menu.</summary>
internal static class GeneratedLists
{
    public static IReadOnlySet<CommandRole> Icons { get; } = new HashSet<CommandRole> { CommandRole.Update, CommandRole.Delete };

    public static IReadOnlySet<CommandRole> Menu { get; } = new HashSet<CommandRole> { CommandRole.Transition, CommandRole.Task };

    /// <summary>
    /// Whether a list offers <paramref name="command"/> in bulk: a shown, selectable command built from a row's id alone, or
    /// a task (whose arguments, if any, one form asks for once for every selected row), with no <c>AppliesWhen</c> a row
    /// could not answer. A delete that asks for values (<see cref="CommandView.ConfirmFields"/>) has no id-only builder, so
    /// it is never one.
    /// </summary>
    public static bool IsBulkAction(CommandView command) =>
        command is { Selectable: true, Hidden: false, AppliesWhen: null, ConfirmFields.Count: 0 }
        && (command.BuildFromId is not null || command.Role == CommandRole.Task);
}

/// <summary>What a generated list view asks of its body, whose item type it does not name.</summary>
internal interface IGeneratedListBody
{
    Task ReloadAsync();
}

/// <summary>
/// The table of a generated list over <typeparamref name="TItem"/>, the list query's item type: a column per visible
/// list field, its header a sort label when the list field set declares the field sortable, the display field linking
/// to the record; quick search (when the list declares a field set), the filter panel, and per row the Edit and Delete
/// icons and a menu of the root's transitions and tasks over one record. Every selectable command is a bulk action. A task over
/// the collection is the list view's header action, not the table's.
/// </summary>
/// <remarks>
/// A row's delete is confirmed and sent at the version read just before it, as the detail page sends it; a
/// version-guarded transition likewise. A bulk run sends each row's command in turn and reports one count and each
/// distinct error once, except a task, which starts as one run over every selected row. A schedulable task's row entry and bulk button carry Schedule… for a user who may manage
/// scheduled tasks; the list offers no View schedules. The item's id and arguments are read by readers compiled once
/// per item type.
/// </remarks>
public sealed partial class GeneratedListBody<TItem> : IGeneratedListBody
{
    // Compiled once per item type, which is the point of the field being per closed type.
#pragma warning disable S2743
    private static readonly Func<object, object?>? idReader = GeneratedViewSupport.IdReaderOf(typeof(TItem));
#pragma warning restore S2743

    private SerginAggregateList<TItem> list = default!;
    private GeneratedCommandActions commands = default!;
    private GeneratedFilterState filters = default!;
    private IReadOnlyList<ListColumn> columns = [];
    private FieldView? titleField;
    private bool canManageSchedules;
    private bool parametersSet;
    private Guid? shownParentId;

    [Parameter]
    [EditorRequired]
    public AggregateViewModel Model { get; set; } = default!;

    /// <summary>The parent's id of a list under a parent: every list query is sent with it.</summary>
    [Parameter]
    public Guid? ParentId { get; set; }

    /// <summary>Filters the list opens with, applied once before its first load; null or empty changes nothing.</summary>
    [Parameter]
    public IReadOnlyList<InitialListFilter>? InitialFilters { get; set; }

    /// <summary>Raised after a command changed records, so the view can refresh what else it shows (the overview).</summary>
    [Parameter]
    public EventCallback OnChanged { get; set; }

    [Inject]
    private ISerginDispatcher Dispatcher { get; set; } = default!;

    [Inject]
    private IUiErrorPresenter ErrorPresenter { get; set; } = default!;

    [Inject]
    private IDialogService DialogService { get; set; } = default!;

    [Inject]
    private IStringLocalizer Localizer { get; set; } = default!;

    [Inject]
    private ICultureFormatter Formatter { get; set; } = default!;

    [Inject]
    private ISnackbar Snackbar { get; set; } = default!;

    [Inject]
    private ActivityPanelState ActivityPanel { get; set; } = default!;

    [Inject]
    private IScopeAuthorization ScopeAuthorization { get; set; } = default!;

    [Inject]
    private IUiTimeZoneStore TimeZones { get; set; } = default!;

    private bool Searchable => Model.ListFieldSet is not null;

    private IReadOnlyList<SerginBulkAction<TItem>> BulkActions { get; set; } = [];

    private RenderFragment? FilterPanel => filters.IsEmpty
        ? null
        : builder =>
        {
            builder.OpenComponent<GeneratedFilterPanel>(0);
            builder.AddAttribute(1, nameof(GeneratedFilterPanel.State), filters);
            builder.CloseComponent();
        };

    // The filters a link opened the list with go out with its first load, as chips; any other list starts with none.
    private bool ApplyFiltersAtStart => InitialFilters is { Count: > 0 };

    private Func<IReadOnlyList<SerginAppliedFilter>>? BuildFilters => filters.IsEmpty ? null : filters.Build;

    /// <summary>
    /// The Schedule dialog's request for running <paramref name="command"/> on <paramref name="items"/>: one target per
    /// row, shown by its display field, and the task's arguments at their declared defaults; the template's own id is ignored
    /// when it is saved.
    /// </summary>
    internal static SerginScheduleRequest ScheduleRequestFor(AggregateViewModel model, CommandView command, IReadOnlyList<TItem> items)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(items);

        FieldView? title = GeneratedViewSupport.TitleFieldOf(model.ListFields, model.ListTitleField);
        GeneratedFormValues arguments = SerginScheduleArguments.Defaults(command);
        Guid first = items.Count > 0 ? IdOf(items[0]) : Guid.Empty;

        // The template's id is the first row's, so a rule over the record (it must exist) checks a real one.
        return new SerginScheduleRequest(
            model.Schema,
            command.Label,
            () => GeneratedViewSupport.TaskTemplateOf(command, first, arguments.Values),
            [.. items.Select(item => new TaskScheduleTarget(IdOf(item)))],
            [.. items.Select(item => GeneratedViewSupport.DisplayOf(item, title, IdOf(item)))],
            TaskView: command,
            ArgumentValues: arguments);
    }

    public Task ReloadAsync() => list.ReloadAsync();

    protected override async Task OnInitializedAsync()
    {
        if (Model.List is null)
        {
            throw new InvalidOperationException($"{Model.Root.FullName} has no list query, so its list view has nothing to load. Add an IListOf<{Model.Root.Name}>.");
        }

        commands = new GeneratedCommandActions(this, _ => Task.CompletedTask, _ => Task.CompletedTask, confirmAsync: ConfirmRowAsync);
        filters = new GeneratedFilterState(Model, new GeneratedFilterServices(Dispatcher, ErrorPresenter, Localizer, Formatter, TimeZones));
        filters.Seed(InitialFilters ?? []);
        titleField = GeneratedViewSupport.TitleFieldOf(Model.ListFields, Model.ListTitleField);
        columns = GeneratedViewSupport.ColumnsOf(Model.ListFields, Model.ListFieldSet, titleField);

        canManageSchedules = Model.HasSchedulableCommand && await ScopeAuthorization.CurrentUserHasAsync(TaskPermissions.Manage);
        BulkActions = [.. BulkActionsOf()];
    }

    // A new parent (a route reused for another parent's records) reloads the rows under it; the first set loads as the table
    // always does. Reloading here, not from the view, guarantees the reload reads the ParentId just set.
    protected override async Task OnParametersSetAsync()
    {
        Guid? previous = shownParentId;
        shownParentId = ParentId;

        if (parametersSet && previous != ParentId)
        {
            await list.ReloadAsync();
        }

        parametersSet = true;
    }

    // The row's title as the list shows it, kept on the run item so the activity list can name it.
    private string LabelOf(TItem item) => GeneratedViewSupport.DisplayOf(item, titleField, IdOf(item));

    private static Guid IdOf(TItem item) => GeneratedViewSupport.IdOf(idReader, item!);

    private RenderFragment CellOf(ListColumn column, TItem item) =>
        GeneratedViewSupport.CellOf(column.Field, column.Field.Get(item!), () => ContextOf([item]), Formatter, Localizer);

    private async Task<ErrorOr<ListQueryResponse<TItem>>> LoadAsync(SerginListRequest request, CancellationToken cancellationToken)
    {
        // The paging is already the query's: SerginAggregateList turned MudTable's 0-based TableState.Page into the
        // 1-based PageIndex (state.Page + 1).
        ListQueryInput input = new(
            request.Paggination,
            request.Term?.Value,
            [.. request.Filtering?.Filters ?? []],
            [.. request.Sorting?.Sorts ?? []],
            ParentId);

        ViewSendResult result = await Model.List!.Invoker.SendAsync(Dispatcher, Model.List.Build(input), cancellationToken);

        if (result.IsError)
        {
            List<Error> errors = [.. result.Errors];
            return errors;
        }

        return (ListQueryResponse<TItem>)result.Value!;
    }

    private void OnFilterRemoved(SerginAppliedFilter filter) => filters.Clear(filter.Id);

    private void OnFiltersReset() => filters.ClearAll();

    private Task OnFilterPanelOpenedAsync() => filters.LoadAsync();

    private async Task ChangedAsync()
    {
        await list.ReloadAsync();
        await OnChanged.InvokeAsync();
    }

    // ---- Rows ----

    private IReadOnlyList<SerginPageAction> IconActionsOf(TItem item) =>
        commands.For(
            Model, IdOf(item), _ => [], GeneratedLists.Icons, delete: command => DeleteRowAsync(command, item), record: item, links: ViewLinkPlacement.BeforeCommands, row: true);

    private IReadOnlyList<SerginPageAction> MenuActionsOf(TItem item) =>
        commands.For(
            Model, IdOf(item), command => RowMenuItemsOf(command, item), GeneratedLists.Menu, run: command => RunRowAsync(command, item), record: item, row: true);

    private AggregateViewContext ContextOf(IReadOnlyList<TItem> items) =>
        new(items.Count == 1 ? items[0] : null, Version: null, ChangedAsync, [.. items.Select(IdOf)]);

    // The item's properties (value objects read through) fill a text's placeholders, plus {Name}, its display field.
    private Dictionary<string, object?> ArgumentsOf(TItem item) =>
        GeneratedViewSupport.ArgumentsOf(Model.ListItemArguments, item, GeneratedViewSupport.DisplayOf(item, titleField, IdOf(item)));

    private List<SerginMenuItem> RowMenuItemsOf(CommandView command, TItem item)
    {
        List<SerginMenuItem> items = [];

        if (command.Task is { Schedulable: true } && canManageSchedules)
        {
            items.Add(new SerginMenuItem(
                TaskUiTexts.ScheduleAction,
                Icons.Material.Outlined.Schedule,
                EventCallback.Factory.Create(this, () => DialogService.ShowScheduleAsync(ScheduleRequestFor(Model, command, [item]))),
                command.Permissions.FirstOrDefault(),
                command.AnyScope));
        }

        foreach (CommandMenuItemView configured in command.MenuItems)
        {
            items.Add(new SerginMenuItem(
                configured.Label,
                configured.Icon,
                EventCallback.Factory.Create(this, () => configured.OnClick(ContextOf([item]))),
                configured.Permission,
                command.AnyScope));
        }

        return items;
    }

    private async Task RunRowAsync(CommandView command, TItem item)
    {
        // A task with arguments asks for them in its dialog, which starts it over the row.
        if (command is { Task: not null, TaskFields.Count: > 0 })
        {
            await AskTaskArgumentsAsync(command, [item]);
            return;
        }

        ErrorOr<Success> result = await commands.WhileRunningAsync(command, () => SendAsync(command, item));

        if (result.IsError)
        {
            ErrorPresenter.Notify(result.Errors);
        }
        else if (command.Task is not null)
        {
            // Only started: nothing has changed yet, so the rows are not read again.
            ActivityPanel.NotifyStarted(Snackbar, Localizer, Localizer.Text(ShellTexts.CommandActions.TaskStarted));
            return;
        }
        else if (command.SucceededText is { } succeeded)
        {
            Snackbar.Add(Localizer.Text(succeeded, ArgumentsOf(item)), Severity.Success);
        }

        await ChangedAsync();
    }

    // A row transition declared with Confirm(...): its texts filled from the row, the button its confirm label or its own.
    private Task<bool> ConfirmRowAsync(CommandView command, object? record) =>
        DialogService.ConfirmDeleteAsync(
            Localizer,
            command.ConfirmTitle ?? command.Label,
            command.ConfirmText!,
            record is TItem item ? ArgumentsOf(item) : null,
            command.ConfirmLabel ?? command.Label);

    private async Task DeleteRowAsync(CommandView command, TItem item)
    {
        if (!await DialogService.ConfirmDeleteAsync(
                Localizer,
                command.ConfirmTitle ?? CommonTexts.Delete,
                command.ConfirmText ?? ShellTexts.CommandActions.DeleteConfirm,
                ArgumentsOf(item),
                command.ConfirmLabel ?? command.Label))
        {
            return;
        }

        ErrorOr<Success> result = await commands.WhileRunningAsync(command, () => SendAsync(command, item));

        if (result.IsError)
        {
            ErrorPresenter.Notify(result.Errors);
        }

        await ChangedAsync();
    }

    // A version-guarded command is checked against the version read just before it, as the detail page holds it; a stale
    // answer surfaces as an error and the reload shows the list as it now is. A task is started over the row,
    // with no version read.
    private async Task<ErrorOr<Success>> SendAsync(CommandView command, TItem item)
    {
        Guid id = IdOf(item);

        if (command.Task is not null)
        {
            ViewSendResult started = await GeneratedViewSupport.SendFromIdAsync(Dispatcher, command, id, version: null, LabelOf(item));
            return started.IsError ? ErrorsOf(started) : Result.Success;
        }

        object request = command.BuildFromId!(id);

        if (!command.RequiresVersion)
        {
            ViewSendResult sent = await command.Invoker.SendAsync(Dispatcher, request);
            return sent.IsError ? ErrorsOf(sent) : Result.Success;
        }

        RowVersion? version = null;

        if (Model.GetOne is { } getOne)
        {
            ViewSendResult loaded = await getOne.Invoker.SendVersionedAsync(Dispatcher, getOne.Build(id), expected: null);

            if (loaded.IsError)
            {
                return ErrorsOf(loaded);
            }

            version = loaded.Version;
        }

        ViewSendResult result = await command.Invoker.SendVersionedAsync(Dispatcher, request, version);

        return result.IsError ? ErrorsOf(result) : Result.Success;
    }

    private static List<Error> ErrorsOf(ViewSendResult result) => [.. result.Errors];

    // ---- Bulk ----

    private IEnumerable<SerginBulkAction<TItem>> BulkActionsOf()
    {
        foreach (CommandView command in Model.Commands.Where(GeneratedLists.IsBulkAction))
        {
            PermissionDefinition? permission = command.Permissions.FirstOrDefault();

            if (command.Role == CommandRole.Delete)
            {
                yield return new SerginBulkAction<TItem>(
                    command.Label, command.Icon, SerginActionKind.Danger, items => DeleteSelectedAsync(command, items), permission, command.AnyScope);
            }
            else if (command.Role is CommandRole.Transition or CommandRole.Task)
            {
                IReadOnlyList<SerginBulkMenuItem<TItem>> menu = command.Task is { Schedulable: true } && canManageSchedules
                    ?
                    [
                        new SerginBulkMenuItem<TItem>(
                            TaskUiTexts.ScheduleAction,
                            Icons.Material.Outlined.Schedule,
                            items => DialogService.ShowScheduleAsync(ScheduleRequestFor(Model, command, items)),
                            permission,
                            command.AnyScope),
                    ]
                    : [];

                yield return new SerginBulkAction<TItem>(
                    command.Label,
                    command.Icon,
                    command.Kind,
                    items => RunSelectedAsync(command, items),
                    permission,
                    command.AnyScope,
                    menu.Count > 0 ? menu : null);
            }
        }
    }

    private async Task RunSelectedAsync(CommandView command, IReadOnlyList<TItem> items)
    {
        if (command.Task is not null)
        {
            await StartSelectedAsync(command, items);
            return;
        }

        SerginBulkOutcome outcome = await SerginBulk.RunAsync(items, item => SendAsync(command, item));

        outcome.Report(ErrorPresenter, Snackbar, Localizer, Formatter, command.BulkSucceededText ?? ShellTexts.CommandActions.BulkDone);
        await ChangedAsync();
    }

    /// <summary>
    /// Opens a task's argument dialog over <paramref name="items"/>: one form whose values every row's run item takes;
    /// answers its reference. Internal for the argument form tests.
    /// </summary>
    internal Task<IDialogReference> AskTaskArgumentsAsync(CommandView command, IReadOnlyList<TItem> items) =>
        DialogService.ShowTaskFormAsync(command, [.. items.Select(item => new TaskTarget(IdOf(item), LabelOf(item)))]);

    // A task runs as one run over every selected row, not a send per row; one with arguments asks for them once, in its
    // dialog, for every row. The reload clears the selection.
    private async Task StartSelectedAsync(CommandView command, IReadOnlyList<TItem> items)
    {
        if (command.TaskFields.Count > 0)
        {
            IDialogReference dialog = await AskTaskArgumentsAsync(command, items);

            if (await dialog.Result is { Canceled: false })
            {
                await ChangedAsync();
            }

            return;
        }

        ViewSendResult result = await GeneratedViewSupport.StartManyAsync(
            Dispatcher, command, [.. items.Select(item => new TaskTarget(IdOf(item), LabelOf(item)))]);

        if (result.IsError)
        {
            ErrorPresenter.Notify(result.Errors);
        }
        else
        {
            GeneratedTaskStarts.Notify(
                ActivityPanel, Snackbar, Localizer, Formatter, items.Count, GeneratedTaskStarts.SkippedOf(result));
        }

        await ChangedAsync();
    }

    private async Task DeleteSelectedAsync(CommandView command, IReadOnlyList<TItem> items)
    {
        if (!await DialogService.ConfirmDeleteAsync(
                Localizer,
                command.ConfirmManyTitle ?? CommonTexts.Delete,
                command.ConfirmManyText ?? ShellTexts.CommandActions.DeleteManyConfirm,
                new { Count = Formatter.Number(items.Count) }))
        {
            return;
        }

        SerginBulkOutcome outcome = await SerginBulk.RunAsync(items, item => SendAsync(command, item));

        outcome.Report(ErrorPresenter, Snackbar, Localizer, Formatter, command.BulkSucceededText ?? CommonTexts.BulkDeleted);
        await ChangedAsync();
    }
}
