using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Sergin.SharedKernel.Application.Commands.Types;

namespace Sergin.SharedKernel.Presentation.Blazor.Aggregates;

/// <summary>
/// The view configuration mistakes that refuse host start, each naming the configuration and the offending type,
/// property or route. <see cref="AggregateViewRegistry.Build"/> runs every check its requests can answer (two
/// configurations for one root; a command, detail, list or form naming a request not the root's; routes promising a
/// page with no query or command behind it; a task argument no form can build, a Page-mode task without its route; a field
/// override on an unknown property); <see cref="Ensure"/> checks the configured
/// routes against the routable components, once the UI assemblies are known.
/// </summary>
public static class AggregateViewGuard
{
    private static readonly string emptyId = Guid.Empty.ToString("D", CultureInfo.InvariantCulture);

    /// <summary>Every configured route must match a routable component's <c>[Route]</c> template in <paramref name="uiAssemblies"/>.</summary>
    public static void Ensure(AggregateViewRegistry views, IEnumerable<Assembly> uiAssemblies)
    {
        ArgumentNullException.ThrowIfNull(views);
        ArgumentNullException.ThrowIfNull(uiAssemblies);

        HashSet<string> templates = new(
            uiAssemblies
                .Distinct()
                .SelectMany(assembly => assembly.GetExportedTypes())
                .Where(typeof(IComponent).IsAssignableFrom)
                .SelectMany(component => component.GetCustomAttributes<RouteAttribute>(inherit: false))
                .Select(route => Normalize(route.Template)),
            StringComparer.OrdinalIgnoreCase);

        string[] missing =
        [
            .. views.All.SelectMany(model => RoutesOf(model.Routes)
                .Where(route => !templates.Contains(Normalize(route)))
                .Select(route => $"  {model.Configuration.FullName} ({model.Root.Name}): \"{route}\"")),
            .. views.All.SelectMany(model => model.Children.SelectMany(child => RoutesOf(child.Routes)
                .Where(route => !templates.Contains(Normalize(route)))
                .Select(route => $"  {model.Configuration.FullName} ({model.Root.Name}, child {child.Child.Name}): \"{route}\""))),
            .. views.All.SelectMany(model => (model.Links ?? [])
                .Select(link => link.Href(Guid.Empty))
                .Where(route => !templates.Contains(Normalize(route)))
                .Select(route => $"  {model.Configuration.FullName} ({model.Root.Name}, link): \"{route}\"")),
            .. views.All.SelectMany(model => model.Commands
                .Where(command => command.PageRoute is not null)
                .Select(command => (command, route: command.PageRoute!(command.Role == CommandRole.CollectionTask ? null : Guid.Empty)))
                .Where(page => !templates.Contains(Normalize(page.route)))
                .Select(page => $"  {model.Configuration.FullName} ({model.Root.Name}, {page.command.Request.Name}'s form page): \"{page.route}\"")),
        ];

        if (missing.Length > 0)
        {
            throw new InvalidOperationException(
                "Aggregate view configurations name routes no routable component declares with @page; a generated view's "
                + "links would 404:"
                + Environment.NewLine
                + string.Join(Environment.NewLine, missing));
        }
    }

    /// <summary>
    /// A transition or delete is sent for one record: its constructor must take the id and nothing else, except that a
    /// delete may take the id and further shown values, which its confirm asks for (<see cref="CommandView.ConfirmFields"/>). A hidden command is never sent, so it is not held to this.
    /// </summary>
    private static void EnsureIdOnly(DeclaredView view, IReadOnlyCollection<CommandView> commands)
    {
        CommandView? offender = commands.FirstOrDefault(command =>
            !command.Hidden
            && command.Role is CommandRole.Transition or CommandRole.Delete
            && command.BuildFromId is null
            && command is not { Role: CommandRole.Delete, ConfirmFields.Count: > 0 });

        if (offender is not null)
        {
            throw Refuse(
                view,
                $"{offender.Request.FullName} is a {offender.Role} command, which a generated view sends from the record's id alone"
                + (offender.Role == CommandRole.Delete ? " (or, for a delete, the id and the values its confirm asks for)" : string.Empty)
                + ", but its constructor takes more than the id. Give it a constructor of only the id, or model it as an update or set-property command.");
        }
    }

    /// <summary>A delete's further values are asked for in its confirm, so each must be shown: a <c>NotShown</c> one could not be filled.</summary>
    internal static void RefuseUnshownConfirmValues(DeclaredView view, Type request, IReadOnlyCollection<string> unshown) =>
        throw Refuse(
            view,
            $"{request.FullName} is a delete whose constructor takes {string.Join(", ", unshown)} beside the Id, which its confirm "
            + $"dialog asks for, but its configuration marks {(unshown.Count == 1 ? "it" : "them")} NotShown, so the dialog could not "
            + "fill " + (unshown.Count == 1 ? "it" : "them") + ". Show " + (unshown.Count == 1 ? "it" : "them")
            + $", give the delete a constructor of only the id, or Command<{request.Name}>().Hidden() it.");

    /// <summary>
    /// <c>Confirm(...)</c> is asked before a root's transition, task over one record or delete and a child's removal; on any other command (an
    /// update links to its form, a set-property opens its own editor) no view would ask it.
    /// </summary>
    internal static void EnsureConfirmAsked(DeclaredView view, Type request, CommandRole role, bool child)
    {
        bool asked = child ? role == CommandRole.RemoveChild : role is CommandRole.Transition or CommandRole.Task or CommandRole.Delete;

        if (!asked)
        {
            throw Refuse(
                view,
                $"Command<{request.Name}>().Confirm(...) declares a confirm on {request.FullName}, a {(child ? "child " : string.Empty)}{role} "
                + "command, which no generated view asks before sending: only a root's transition, task over one record or delete and a child's removal ask. "
                + "Remove the Confirm(...).");
        }
    }

    /// <summary>
    /// <c>ConfirmDelete(...)</c> and <c>ConfirmDeleteMany(...)</c> word a root's delete or a child's removal; on any other
    /// command they are ignored (an update) or ask with delete texts (a transition, which declares <c>Confirm(...)</c>).
    /// </summary>
    internal static void EnsureConfirmDeleteOnDelete(DeclaredView view, Type request, CommandRole role, bool child)
    {
        bool deletes = child ? role == CommandRole.RemoveChild : role == CommandRole.Delete;

        if (!deletes)
        {
            throw Refuse(
                view,
                $"Command<{request.Name}>().ConfirmDelete(...) words a delete confirm on {request.FullName}, a {(child ? "child " : string.Empty)}{role} "
                + "command: only a root's delete and a child's removal take one. Use Confirm(...) for a transition, or remove it.");
        }
    }

    /// <summary>
    /// A view builds a shown task from its form: every argument the form does not show (marked <c>NotShown</c>) must be
    /// buildable without it, by a declared default or as null. A hidden task is never started, so it is not held to this.
    /// </summary>
    internal static void EnsureTaskArgumentsBuildable(DeclaredView view, Type request, string? taskName, IReadOnlyCollection<string> unbuildable)
    {
        if (unbuildable.Count == 0)
        {
            return;
        }

        string them = unbuildable.Count == 1 ? "it" : "them";

        throw Refuse(
            view,
            $"{request.FullName} is a task (\"{taskName}\") whose argument{(unbuildable.Count == 1 ? string.Empty : "s")} "
            + $"{string.Join(", ", unbuildable)} no form can build: its configuration marks {them} NotShown, and {them} "
            + $"{(unbuildable.Count == 1 ? "has" : "have")} no default and cannot be null. Show {them}, give {them} a default, or "
            + $"Command<{request.Name}>().Hidden() the task.");
    }

    /// <summary>
    /// <c>PageRoute(...)</c> names a task's form page, so a shown task in <see cref="SerginEditMode.Page"/> needs one, and
    /// it is refused anywhere else, where no view would link to it.
    /// </summary>
    internal static void EnsurePageRoute(DeclaredView view, Type request, bool task, SerginEditMode mode, Func<Guid?, string>? route, bool hidden)
    {
        if (route is not null && (!task || mode != SerginEditMode.Page))
        {
            throw Refuse(
                view,
                $"Command<{request.Name}>().PageRoute(...) names a form page for {request.FullName}, but only a task declared "
                + $"Edit(SerginEditMode.Page) is offered on one. Declare Edit(SerginEditMode.Page), or remove the PageRoute(...).");
        }

        if (task && !hidden && mode == SerginEditMode.Page && route is null)
        {
            throw Refuse(
                view,
                $"{request.FullName} is a task declared Edit(SerginEditMode.Page), so its action links to a form page, but no "
                + $"route names it. Declare Command<{request.Name}>().PageRoute(...) with the route of the page hosting "
                + "SerginGeneratedTaskFormView.");
        }
    }

    /// <summary>GetOne and audit queries are sent from the record's id alone; an overview takes no arguments.</summary>
    private static void EnsureQueryShapes(DeclaredView view, Type? getOne, Type? overview, Type? entityOverview, Type? audit)
    {
        if (new[] { getOne, entityOverview, audit }.OfType<Type>().FirstOrDefault(query => !RequestFactory.IsIdOnly(query)) is { } query)
        {
            throw Refuse(
                view,
                $"{query.FullName} is loaded from the record's id alone, but its constructor takes more than the id. Give it a constructor of only the id.");
        }

        if (overview is not null && !RequestFactory.IsParameterless(overview))
        {
            throw Refuse(view, $"{overview.FullName} is an overview over the whole collection, so its constructor must take no arguments.");
        }
    }

    internal static void EnsureOnePerRoot(IReadOnlyCollection<DeclaredView> declared)
    {
        string[] duplicates =
        [
            .. declared
                .GroupBy(view => view.Builder.Root)
                .Where(group => group.Count() > 1)
                .Select(group => $"{group.Key.FullName} ({string.Join(", ", group.Select(view => view.Configuration.FullName))})"),
        ];

        if (duplicates.Length > 0)
        {
            throw new InvalidOperationException(
                $"More than one aggregate view configuration is declared for: {string.Join("; ", duplicates)}. "
                + "Declare each root's views in exactly one IAggregateViewConfiguration<T>.");
        }
    }

    /// <summary>What the configuration named must be the root's: its commands, its GetOne and list records, its forms; its routes need their queries.</summary>
    internal static void EnsureConfigured(
        DeclaredView view,
        IReadOnlyCollection<CommandView> commands,
        Type? getOne,
        Type? getOneResponse,
        Type? list,
        Type? listItem,
        Type? create,
        Type? update,
        Type? overview,
        Type? entityOverview,
        Type? audit,
        Type? tree = null)
    {
        AggregateViewBuilder builder = view.Builder;

        EnsureCommandsOfRoot(view, commands);
        EnsureIdOnly(view, commands);
        EnsureQueryShapes(view, getOne, overview, entityOverview, audit);
        EnsureRecord(view, builder.Root.Name, builder.DetailFields?.Record, getOneResponse, "Detail", "GetOne query's response");
        EnsureRecord(view, builder.Root.Name, builder.ListFields?.Record, listItem, "List", "list query's item");

        if (builder.Forms.Keys.FirstOrDefault(command => command != create && command != update) is { } form)
        {
            throw Refuse(view, $"Form<{form.Name}>() names {form.FullName}, which is not {builder.Root.Name}'s create or update command.");
        }

        // Before the routes: a parented list's own route rule names the real mistake.
        EnsureListParent(view, list, overview);

        AggregateViewRoutes routes = builder.DeclaredRoutes;

        EnsureDetailUnderParent(view);

        if ((routes.Detail is not null || routes.DetailUnderParent is not null || routes.Edit is not null) && getOne is null)
        {
            throw Refuse(view, $"its routes promise a {builder.Root.Name} detail page, but no IGetOneQuery<{builder.Root.Name}, …> exists to load it.");
        }

        // A root read as a tree names the tree's page as its list route: the trail's list step and where a delete leaves to.
        if (routes.List is not null && list is null && tree is null)
        {
            throw Refuse(
                view,
                $"its routes promise a {builder.Root.Name} list page, but no IListOf<{builder.Root.Name}> query exists to fill it "
                + $"(nor an ITreeQuery<{builder.Root.Name}>, whose page a list route may name).");
        }

        if (routes.Create is not null && create is null)
        {
            throw Refuse(view, $"its routes promise a {builder.Root.Name} create form, but no ICreateCommand<{builder.Root.Name}, …> exists to send.");
        }

        if (routes.Edit is not null && update is null)
        {
            throw Refuse(view, $"its routes promise a {builder.Root.Name} edit form, but no IUpdateCommand<{builder.Root.Name}, …> exists to send.");
        }
    }

    /// <summary>
    /// A detail route under a parent (<c>DetailUnderParent</c>) needs the parent the record belongs to (<c>BelongsTo</c>),
    /// replaces <c>Routes(detail: …)</c> rather than joining it, and carries both the parent's id and the record's.
    /// </summary>
    private static void EnsureDetailUnderParent(DeclaredView view)
    {
        AggregateViewBuilder builder = view.Builder;
        string root = builder.Root.Name;

        if (builder.DeclaredRoutes.DetailUnderParent is not { } detail)
        {
            return;
        }

        if (builder.DeclaredBelongsTo is null)
        {
            throw Refuse(view, $"DetailUnderParent(…) builds {root}'s detail route from a parent's id, but {root} declares no BelongsTo<TParent, …>(…) to read it from.");
        }

        if (builder.DeclaredRoutes.Detail is not null)
        {
            throw Refuse(view, $"{root} names its detail route twice: Routes(detail: …) and DetailUnderParent(…). Keep one.");
        }

        // Sampled with distinct ids: a route that drops either would send every record, or every parent, to one address.
        var parent = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var id = Guid.Parse("44444444-4444-4444-4444-444444444444");
        string route = detail(parent, id);

        if (!route.Contains(parent.ToString(), StringComparison.OrdinalIgnoreCase) || !route.Contains(id.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            throw Refuse(view, $"DetailUnderParent(…) builds \"{route}\" from the parent id {parent} and the id {id}, and it must carry both.");
        }
    }

    /// <summary>
    /// A list query under a parent (<c>IUnderParent</c>) is routed with <c>ListUnder&lt;TParent&gt;</c> naming that parent, and
    /// nothing else is: its list route needs the parent's id, which a plain list route cannot carry. Such a root has no
    /// <c>IOverviewQuery</c>: an overview is of the whole collection, and the list would send it without the parent's id.
    /// </summary>
    private static void EnsureListParent(DeclaredView view, Type? list, Type? overview)
    {
        AggregateViewBuilder builder = view.Builder;
        string root = builder.Root.Name;
        Type? parent = list is null ? null : CommandTypes.TargetOf(list)?.Parent;
        Type? declared = builder.ListParent;

        if (parent is not null && declared is null)
        {
            throw Refuse(
                view,
                $"{root}'s list query {list!.FullName} is listed under a {parent.Name}, so its list route carries the parent's id: "
                + $"declare it with ListUnder<{parent.Name}>(…){(builder.DeclaredRoutes.List is null ? string.Empty : ", not Routes(list: …)")}.");
        }

        if (declared is null)
        {
            return;
        }

        if (parent is null)
        {
            throw Refuse(
                view,
                $"ListUnder<{declared.Name}>() lists {root} under a parent, but {root}'s list query "
                + $"{list?.FullName ?? "(there is none)"} is no IUnderParent<{declared.Name}, …>.");
        }

        if (parent != declared)
        {
            throw Refuse(
                view,
                $"ListUnder<{declared.Name}>() names {declared.FullName}, but {root}'s list query {list!.FullName} is listed under "
                + $"{parent.FullName}. Declare ListUnder<{parent.Name}>(…).");
        }

        if (builder.DeclaredRoutes.List is not null)
        {
            throw Refuse(view, $"{root} is listed under a {parent.Name} with ListUnder<{parent.Name}>(…), so Routes(list: …) has no page to name.");
        }

        if (overview is not null)
        {
            throw Refuse(
                view,
                $"{root} is listed under a {parent.Name} with ListUnder<{parent.Name}>(…), but {overview.FullName} is an overview of "
                + $"every {root}, which its list would send without the {parent.Name}'s id. Remove the IOverviewQuery<{root}>.");
        }

        // Sampled with a distinct id: a route that drops it would list every parent's records under the same address.
        var sample = Guid.Parse("33333333-3333-3333-3333-333333333333");
        string route = builder.DeclaredRoutes.ListUnderParent!(sample);

        if (!route.Contains(sample.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            throw Refuse(view, $"ListUnder<{parent.Name}>(…) builds \"{route}\" from the parent id {sample}, and it must carry it.");
        }
    }

    /// <summary>
    /// A root listed under a parent shows the parent in its trail, loaded through the parent's own model: the parent needs a
    /// view configuration and a GetOne query. A root that belongs to a parent (<c>BelongsTo</c>) links its trail and its
    /// delete to the parent's detail page: the parent needs a view configuration with a detail route.
    /// </summary>
    internal static void EnsureParents(IReadOnlyDictionary<Type, AggregateViewModel> models)
    {
        foreach (AggregateViewModel model in models.Values)
        {
            if (model.BelongsTo is { } belongsTo
                && models.GetValueOrDefault(belongsTo.Parent) is not { Routes.Detail: not null })
            {
                throw new InvalidOperationException(
                    $"Aggregate view configuration {model.Configuration.FullName}: BelongsTo<{belongsTo.Parent.Name}, …>() names "
                    + $"{belongsTo.Parent.FullName}, which "
                    + (models.ContainsKey(belongsTo.Parent) ? "declares no detail route" : "no aggregate view configuration declares")
                    + $"; {model.Root.Name}'s trail and delete link to the parent's detail page. Give {belongsTo.Parent.Name} a view "
                    + "configuration with Routes(detail: …).");
            }

            if (model.Parent is not { } parent)
            {
                continue;
            }

            if (!models.TryGetValue(parent, out AggregateViewModel? parentModel))
            {
                throw new InvalidOperationException(
                    $"Aggregate view configuration {model.Configuration.FullName}: ListUnder<{parent.Name}>() lists {model.Root.Name} under "
                    + $"{parent.FullName}, which no aggregate view configuration declares; its list's trail shows the parent through the "
                    + $"parent's own views. Add an IAggregateViewConfiguration<{parent.Name}>.");
            }

            if (parentModel.GetOne is null)
            {
                throw new InvalidOperationException(
                    $"Aggregate view configuration {model.Configuration.FullName}: ListUnder<{parent.Name}>() lists {model.Root.Name} under "
                    + $"{parent.FullName}, which has no IGetOneQuery<{parent.Name}, …> to load the parent record with.");
            }
        }
    }

    /// <summary>
    /// A panel key names one detail view: no two views declare the same key, every panel's key is declared by a view, and no
    /// component is added twice under one key.
    /// </summary>
    internal static void EnsurePanelKeys(IReadOnlyDictionary<Type, AggregateViewModel> models, IReadOnlyCollection<DetailPanelView> panels)
    {
        var owners = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (AggregateViewModel model in models.Values.OrderBy(model => model.Root.FullName, StringComparer.Ordinal))
        {
            if (model.PanelKey is { } key)
            {
                Owners(owners, key).Add($"{model.Root.FullName} ({model.Configuration.FullName})");
            }

            foreach (ChildViewModel child in model.Children.Where(child => child.PanelKey is not null))
            {
                Owners(owners, child.PanelKey!).Add($"{model.Root.Name}'s child {child.Child.FullName} ({model.Configuration.FullName})");
            }
        }

        string[] duplicates = [.. owners.Where(pair => pair.Value.Count > 1).Select(pair => $"\"{pair.Key}\" ({string.Join(", ", pair.Value)})")];

        if (duplicates.Length > 0)
        {
            throw new InvalidOperationException(
                $"More than one view declares the same PanelKey: {string.Join("; ", duplicates)}. A panel key names exactly one detail view.");
        }

        string[] twice =
        [
            .. panels
                .GroupBy(panel => (panel.Key, panel.Component))
                .Where(group => group.Count() > 1)
                .Select(group => $"{group.Key.Component.Name} under \"{group.Key.Key}\" ({string.Join(", ", group.Select(panel => panel.Configuration.FullName).Distinct(StringComparer.Ordinal))})"),
        ];

        if (twice.Length > 0)
        {
            throw new InvalidOperationException(
                $"A detail panel is added more than once under one panel key: {string.Join("; ", twice)}. "
                + "A component appears once under a key: the page keeps each panel by its component and the record.");
        }

        DetailPanelView? missing = panels.FirstOrDefault(panel => !owners.ContainsKey(panel.Key));

        if (missing is not null)
        {
            throw new InvalidOperationException(
                $"Detail panel configuration {missing.Configuration.FullName} adds {missing.Component.Name} to panel key \"{missing.Key}\", "
                + "which no view declares. Declare it with PanelKey(\"" + missing.Key + "\") on the target root or child view.");
        }
    }

    private static List<string> Owners(Dictionary<string, List<string>> owners, string key)
    {
        if (!owners.TryGetValue(key, out List<string>? list))
        {
            list = [];
            owners[key] = list;
        }

        return list;
    }

    private static void EnsureCommandsOfRoot(DeclaredView view, IReadOnlyCollection<CommandView> commands)
    {
        Type root = view.Builder.Root;

        foreach (Type request in view.Builder.Commands.Keys)
        {
            Type? target = CommandTypes.TargetOf(request)?.Root;

            if (target != root)
            {
                throw Refuse(
                    view,
                    $"Command<{request.Name}>() names {request.FullName}, which is typed to "
                    + $"{target?.FullName ?? "no aggregate"}, not to {root.FullName}.");
            }

            if (commands.All(command => command.Request != request))
            {
                throw Refuse(
                    view,
                    $"Command<{request.Name}>() names {request.FullName}, which is no create, update, delete, transition, "
                    + $"set-property or move command on {root.Name} itself, so no action shows it.");
            }
        }
    }

    private static void EnsureRecord(DeclaredView view, string owner, Type? configured, Type? expected, string method, string what)
    {
        if (configured is not null && configured != expected)
        {
            throw Refuse(
                view,
                $"{method}<{configured.Name}>() names {configured.FullName}, which is not {owner}'s {what} "
                + $"({expected?.FullName ?? "there is none"}).");
        }
    }

    // ---- Edit modes, disabled actions, child entities ----

    /// <summary>
    /// How a set-property command is edited. A child's on a page of its own, declared <c>Edit(SerginEditMode.Page)</c>. A
    /// root's, unless <c>Hidden()</c>, in a dialog or inline: its constructor must be <c>(Id, value)</c>, <c>Page</c> is
    /// refused (a root has no edit page for one value), and <c>Inline</c> needs a GetOne response property named after the
    /// value, which the detail shows and edits in place. An inline choice (a bool or enum value) becomes that detail field
    /// itself, so the field must render: neither <c>Hidden()</c> in <paramref name="detailFields"/> nor replaced by a
    /// <see cref="SerginViewSlot.DetailFields"/> component in <paramref name="slots"/>.
    /// </summary>
    internal static void EnsureEditable(
        DeclaredView view,
        Type request,
        CommandRole role,
        bool child,
        SerginEditMode mode,
        bool hidden,
        Type? getOneResponse,
        FieldSetBuilder? detailFields,
        IReadOnlyDictionary<SerginViewSlot, Type> slots)
    {
        if (role != CommandRole.SetProperty)
        {
            return;
        }

        if (child)
        {
            if (mode != SerginEditMode.Page)
            {
                throw Refuse(
                    view,
                    $"{request.FullName} is a set-property command on a child entity, and edit mode {mode} is not supported for one; "
                    + $"declare Command<{request.Name}>().Edit(SerginEditMode.Page).");
            }

            return;
        }

        if (hidden)
        {
            return;
        }

        string root = view.Builder.Root.Name;
        ParameterInfo[] parameters = request.GetConstructors()[0].GetParameters();

        if (parameters is not [_, _] || parameters.Count(parameter => IsNamed(parameter, "Id")) != 1)
        {
            throw Refuse(
                view,
                $"{request.FullName} is a set-property command on {root}, which a generated view sends from the record's id and one "
                + $"value, but its constructor is ({string.Join(", ", parameters.Select(parameter => parameter.Name))}), not (Id, value). "
                + $"Give it that constructor, model it as an update command, or Command<{request.Name}>().Hidden() it.");
        }

        if (mode == SerginEditMode.Page)
        {
            throw Refuse(
                view,
                $"{request.FullName} is a set-property command on {root} itself, and edit mode {nameof(SerginEditMode.Page)} is only for a "
                + $"child entity's; declare Command<{request.Name}>().Edit(SerginEditMode.Dialog) (the default) or Edit(SerginEditMode.Inline).");
        }

        ParameterInfo valueParameter = parameters.Single(parameter => !IsNamed(parameter, "Id"));
        string value = valueParameter.Name!;

        if (mode != SerginEditMode.Inline)
        {
            return;
        }

        if (getOneResponse?.GetProperty(value, BindingFlags.Public | BindingFlags.Instance) is not { } property)
        {
            throw Refuse(
                view,
                $"{request.FullName} is declared Edit(SerginEditMode.Inline), which edits its value {value} on the detail, but "
                + $"{root}'s GetOne response {getOneResponse?.FullName ?? "(there is none)"} has no property {value} to show it from. "
                + "Add one, or leave the command in its dialog.");
        }

        if (IsChoice(valueParameter.ParameterType))
        {
            EnsureInlineChoiceRenders(view, request, property.Name, detailFields, slots);
        }
    }

    /// <summary>An inline choice is its detail field turned into a select or switch: a hidden or replaced field leaves it nowhere to render.</summary>
    private static void EnsureInlineChoiceRenders(
        DeclaredView view, Type request, string field, FieldSetBuilder? detailFields, IReadOnlyDictionary<SerginViewSlot, Type> slots)
    {
        if (slots.TryGetValue(SerginViewSlot.DetailFields, out Type? slot))
        {
            throw Refuse(
                view,
                $"{request.FullName} is declared Edit(SerginEditMode.Inline) with a choice, which renders as the detail field {field} "
                + $"itself, but the {nameof(SerginViewSlot.DetailFields)} slot ({slot.FullName}) replaces the detail fields, so it would "
                + "render nowhere. Leave the command in its dialog, or remove the slot.");
        }

        if (detailFields?.Overrides.GetValueOrDefault(field) is { Hidden: true })
        {
            throw Refuse(
                view,
                $"{request.FullName} is declared Edit(SerginEditMode.Inline) with a choice, which renders as the detail field {field} "
                + $"itself, but that field is hidden (Field(x => x.{field}).Hidden()), so it would render nowhere. Show the field, or "
                + "leave the command in its dialog.");
        }
    }

    // A bool or enum value, or a value object wrapping one: the kinds an inline edit renders as a switch or select.
    private static bool IsChoice(Type type)
    {
        Type? primitive = ValueObjects.PrimitiveOf(type);
        primitive = primitive is null ? null : Nullable.GetUnderlyingType(primitive) ?? primitive;

        return primitive == typeof(bool) || primitive is { IsEnum: true };
    }

    private static bool IsNamed(ParameterInfo parameter, string name) => string.Equals(parameter.Name, name, StringComparison.OrdinalIgnoreCase);

    /// <summary><c>DisabledWhen&lt;TRecord&gt;</c> and <c>AppliesWhen&lt;TRecord&gt;</c> read a record the command's views hold: a list item or GetOne response of the root or child.</summary>
    internal static void EnsureDisabledRecord(
        DeclaredView view, Type request, string method, Type disabledRecord, IReadOnlyCollection<Type?> records)
    {
        if (!records.Contains(disabledRecord))
        {
            string known = string.Join(", ", records.OfType<Type>().Select(type => type.Name));

            throw Refuse(
                view,
                $"Command<{request.Name}>().{method}<{disabledRecord.Name}>() reads {disabledRecord.FullName}, which is no record "
                + $"of the command's views ({(known.Length == 0 ? "there are none" : known)}).");
        }
    }

    /// <summary>
    /// The two commands of an <c>IReverseOf</c> pair are offered exactly when the other is not, so exactly one of them
    /// declares <c>AppliesWhen</c>: neither leaves no rule, both two that may disagree.
    /// </summary>
    internal static void EnsureReversePair(DeclaredView view, Type request, Type partner, bool declaredHere, bool declaredThere)
    {
        if (declaredHere == declaredThere)
        {
            throw Refuse(
                view,
                $"{request.FullName} and {partner.FullName} are an IReverseOf pair, offered exactly when the other is not, so exactly one of "
                + $"them declares AppliesWhen<TRecord>(...); {(declaredHere ? "both do" : "neither does")}. Declare it on Command<{request.Name}>() "
                + $"or Command<{partner.Name}>(), not {(declaredHere ? "both" : "neither")}.");
        }
    }

    /// <summary>A child's <c>IReverseOf</c> pair may not declare <c>AppliesWhen</c>: child views do not apply it, so both are offered.</summary>
    internal static void RefuseChildAppliesWhen(DeclaredView view, Type child, Type request, Type partner) =>
        throw Refuse(
            view,
            $"{request.FullName} and {partner.FullName} are an IReverseOf pair on the child entity {child.Name}, and "
            + $"Command<{request.Name}>() declares AppliesWhen<TRecord>(...), which child views do not apply: both commands of a "
            + "child pair are offered. Remove the AppliesWhen.");

    /// <summary>A command that edits a child on a page of its own: its update, or one declared <c>Edit(SerginEditMode.Page)</c>.</summary>
    internal static bool IsEditCommand(CommandView command) =>
        command.Role == CommandRole.Update || command.EditMode == SerginEditMode.Page;

    /// <summary>
    /// What a child's declaration names must be its own: its commands, GetOne response and list item, its forms; its
    /// routes need their query or command; it has at most one edit command; a remove or transition is sent from the ids alone.
    /// </summary>
    internal static void EnsureChild(
        DeclaredView view,
        Type child,
        ChildViewBuilder declared,
        IReadOnlyCollection<CommandView> commands,
        Type? getOne,
        Type? getOneResponse,
        Type? listItem,
        Type? add,
        CommandView? editCommand)
    {
        Type root = view.Builder.Root;

        EnsureChildCommands(view, child, declared, commands);

        if (commands.FirstOrDefault(command => command.Role is CommandRole.Transition or CommandRole.RemoveChild && command.BuildFromIds is null) is { } offender)
        {
            throw Refuse(
                view,
                $"{offender.Request.FullName} is a {offender.Role} command, which a generated view sends from the root's id and the "
                + $"child's alone, but its constructor is not (RootId, Id). Give it that constructor, or model it as an update or set-property command.");
        }

        if ((declared.ListFields as IListFilterDeclarations)?.FilterComponents.Keys.FirstOrDefault() is { } filter)
        {
            throw Refuse(
                view,
                $"List<…>(list => list.Filter(\"{filter}\", …)) on Child<{child.Name}> has no effect: a child list section has no filter panel. Remove it.");
        }

        if (getOne is not null && !RequestFactory.IsChildIdOnly(getOne))
        {
            throw Refuse(view, $"{getOne.FullName} is loaded from the root's id and the child's alone, but its constructor is not (RootId, Id).");
        }

        EnsureRecord(view, child.Name, declared.DetailFields?.Record, getOneResponse, "Detail", "GetOne query's response");
        EnsureRecord(view, child.Name, declared.ListFields?.Record, listItem, "List", "list query's item");

        if (declared.Forms.Keys.FirstOrDefault(command => command != add && command != editCommand?.Request) is { } form)
        {
            throw Refuse(view, $"Form<{form.Name}>() on Child<{child.Name}> names {form.FullName}, which is not {child.Name}'s add or edit command.");
        }

        CommandView[] editors = [.. commands.Where(IsEditCommand)];

        if (editors.Length > 1)
        {
            throw Refuse(
                view,
                $"{child.Name} has more than one edit command ({string.Join(", ", editors.Select(command => command.Request.FullName))}); "
                + "a generated child page edits with exactly one: its update, or one command declared Edit(SerginEditMode.Page).");
        }

        ChildViewRoutes routes = declared.DeclaredRoutes;

        if (editCommand is not null && routes.Edit is null)
        {
            throw Refuse(
                view,
                $"{editCommand.Request.FullName} edits {child.Name} on a page of its own, but Child<{child.Name}>().Routes(...) names no edit route.");
        }

        if (editCommand is null && routes.Edit is not null)
        {
            throw Refuse(
                view,
                $"its routes promise a {child.Name} edit page, but {child.Name} has no IUpdateCommand<{root.Name}, …, {child.Name}, …> "
                + "and no command declared Edit(SerginEditMode.Page) to send.");
        }

        EnsureChildRoutesCarryIds(view, child, routes);

        if (routes.Create is not null && add is null)
        {
            throw Refuse(view, $"its routes promise a {child.Name} create form, but no IAddChildCommand<{root.Name}, …, {child.Name}, …> exists to send.");
        }

        if (routes.Detail is not null && getOne is null)
        {
            throw Refuse(view, $"its routes promise a {child.Name} detail page, but no IChildGetOneQuery<{root.Name}, …, {child.Name}, …> exists to load it.");
        }
    }

    // Sampled with two distinct ids: a route that drops one (or writes the child's id where the root's belongs) would link to the wrong page.
    private static void EnsureChildRoutesCarryIds(DeclaredView view, Type child, ChildViewRoutes routes)
    {
        var rootId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var childId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        string root = rootId.ToString();
        string childText = childId.ToString();

        (string Name, string? Route, bool NeedsChild)[] sampled =
        [
            ("create", routes.Create?.Invoke(rootId), false),
            ("detail", routes.Detail?.Invoke(rootId, childId), true),
            ("edit", routes.Edit?.Invoke(rootId, childId), true),
        ];

        foreach ((string name, string? route, bool needsChild) in sampled)
        {
            if (route is not null
                && (!route.Contains(root, StringComparison.OrdinalIgnoreCase)
                    || needsChild && !route.Contains(childText, StringComparison.OrdinalIgnoreCase)))
            {
                throw Refuse(
                    view,
                    $"Child<{child.Name}>().Routes(...) {name} route builds \"{route}\" from the root id {root}"
                    + $"{(needsChild ? $" and the child id {childText}" : string.Empty)}, and it must carry "
                    + $"{(needsChild ? "both" : "the root id")}.");
            }
        }
    }

    /// <summary>
    /// A child drawn by its own component (<c>Section&lt;TComponent&gt;()</c>) declares nothing the generated child views would
    /// read: no routes, list, detail, form or command, each of which would silently do nothing. The component takes the
    /// root's context as a <c>[Parameter] AggregateViewContext Context</c>.
    /// </summary>
    internal static void EnsureSection(DeclaredView view, Type child, ChildViewBuilder declared, Type section)
    {
        string[] declarations =
        [
            .. declared.DeclaredRoutes.Any ? ["Routes(...)"] : Array.Empty<string>(),
            .. declared.ListFields is null ? Array.Empty<string>() : ["List(...)"],
            .. declared.DetailFields is null ? Array.Empty<string>() : ["Detail(...)"],
            .. declared.Forms.Keys.Select(form => $"Form<{form.Name}>(...)"),
            .. declared.Commands.Keys.Select(command => $"Command<{command.Name}>()"),
        ];

        if (declarations.Length > 0)
        {
            throw Refuse(
                view,
                $"Child<{child.Name}>() is drawn by {section.FullName} (Section<{section.Name}>()), so the generated child views never read "
                + $"its {string.Join(", ", declarations)}. Remove {(declarations.Length == 1 ? "it" : "them")}, or drop the Section.");
        }

        PropertyInfo? context = section.GetProperty("Context", BindingFlags.Public | BindingFlags.Instance);

        if (context is null || context.PropertyType != typeof(AggregateViewContext) || context.GetCustomAttribute<ParameterAttribute>() is null)
        {
            throw Refuse(
                view,
                $"Child<{child.Name}>() is drawn by {section.FullName}, which has no [Parameter] public AggregateViewContext Context to "
                + "receive the root's record, version, reload and generation. Give it one.");
        }
    }

    private static void EnsureChildCommands(DeclaredView view, Type child, ChildViewBuilder declared, IReadOnlyCollection<CommandView> commands)
    {
        Type root = view.Builder.Root;

        foreach (Type request in declared.Commands.Keys)
        {
            CommandTarget? target = CommandTypes.TargetOf(request);

            if (target is null || target.Root != root || !AggregateTargets.ChildrenNamedBy(request, target).Contains(child))
            {
                throw Refuse(
                    view,
                    $"Command<{request.Name}>() on Child<{child.Name}> names {request.FullName}, which is typed to "
                    + $"{(target is null ? "no aggregate" : target.Root.FullName)}"
                    + $"{(target?.Child is { } other ? $" (child {other.Name})" : string.Empty)}, not to {child.Name} of {root.Name}.");
            }

            if (commands.All(command => command.Request != request))
            {
                throw Refuse(
                    view,
                    $"Command<{request.Name}>() names {request.FullName}, which is no add, remove, update, transition or set-property "
                    + $"command on {child.Name}, so no action shows it.");
            }
        }
    }

    private static InvalidOperationException Refuse(DeclaredView view, string problem) =>
        new($"Aggregate view configuration {view.Configuration.FullName}: {problem}");

    private static IEnumerable<string> RoutesOf(ChildViewRoutes routes)
    {
        string?[] all = [routes.Create?.Invoke(Guid.Empty), routes.Detail?.Invoke(Guid.Empty, Guid.Empty), routes.Edit?.Invoke(Guid.Empty, Guid.Empty)];
        return all.OfType<string>();
    }

    private static IEnumerable<string> RoutesOf(AggregateViewRoutes routes)
    {
        string?[] all =
        [
            routes.List, routes.ListUnderParent?.Invoke(Guid.Empty), routes.Create, routes.Detail?.Invoke(Guid.Empty),
            routes.DetailUnderParent?.Invoke(Guid.Empty, Guid.Empty), routes.Edit?.Invoke(Guid.Empty),
        ];
        return all.OfType<string>();
    }

    /// <summary>A route without its query string, every <c>{…:guid}</c> parameter written as the empty id, so a template and a built route compare.</summary>
    private static string Normalize(string route)
    {
        int query = route.IndexOf('?', StringComparison.Ordinal);
        string path = query < 0 ? route : route[..query];

        return string.Join('/', path.Split('/').Select(segment =>
            segment.StartsWith('{') && segment.EndsWith(":guid}", StringComparison.OrdinalIgnoreCase) ? emptyId : segment));
    }
}
