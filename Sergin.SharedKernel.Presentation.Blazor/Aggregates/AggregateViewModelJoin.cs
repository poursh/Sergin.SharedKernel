using System.Reflection;
using MudBlazor;
using Sergin.SharedKernel.Application.Aggregates;
using Sergin.SharedKernel.Application.Commands;
using Sergin.SharedKernel.Application.Commands.Configuration;
using Sergin.SharedKernel.Application.Commands.Types;
using Sergin.SharedKernel.Presentation.Blazor.Aggregates.Views.Parts;
using Sergin.SharedKernel.Presentation.Blazor.Localizations;
using Sergin.SharedKernel.Presentation.Blazor.Actions;

namespace Sergin.SharedKernel.Presentation.Blazor.Aggregates;

/// <summary>
/// Joins one view configuration with its root's typed requests, their configurations, the root's features and texts,
/// into the root's <see cref="AggregateViewModel"/>; every refusal names the configuration.
/// </summary>
internal sealed class AggregateViewModelJoin(
    DeclaredView view,
    CommandConfigurationRegistry commands,
    AggregateFeatureRegistry aggregates,
    TextCatalog texts,
    AggregateTargets targets)
{
    private readonly AggregateViewBuilder builder = view.Builder;
    private readonly Type root = view.Builder.Root;

    public AggregateViewModel Build()
    {
        Type[] requests =
        [
            .. commands.RequestTypes.Where(type => CommandTypes.TargetOf(type)?.Root == root).OrderBy(type => type.FullName, StringComparer.Ordinal),
        ];

        TextDefinition singular = aggregates.NameOf(root) ?? throw Refuse(
            $"{root.FullName} declares no name. Add Named(...) to its aggregate feature configuration: it is the detail and form title.");

        Type? getOne = Single(requests, typeof(IGetOneQuery<,>));
        Type? list = Single(requests, typeof(IListOf<>));
        Type? create = Single(requests, typeof(ICreateCommand<,>));
        Type? update = Single(requests, typeof(IUpdateCommand<,>));
        Type? getOneResponse = getOne is null ? null : ResponseOf(getOne);
        Type? listItem = list is null ? null : ListItemOf(list);
        CommandView[] commandViews = [.. Commands(requests, builder, singular, child: false, [getOneResponse, listItem], getOneResponse)];

        Type? overview = Single(requests, typeof(IOverviewQuery<>));
        Type? entityOverview = Single(requests, typeof(IEntityOverviewQuery<,>));
        Type? audit = Single(requests, typeof(IAuditQuery<,>));
        Type? tree = Single(requests, typeof(ITreeQuery<>));

        AggregateViewGuard.EnsureConfigured(view, commandViews, getOne, getOneResponse, list, listItem, create, update, overview, entityOverview, audit, tree);
        TreeView? treeView = TreeOf(tree, commandViews.FirstOrDefault(command => command is { Role: CommandRole.Move, Hidden: false }));
        string? createParent = CreateParentOf(create, update);

        IReadOnlyList<FieldView> detailFields = Fields(getOneResponse, CategoryOf(getOne), builder.DetailFields, out string? detailTitle);
        IReadOnlyList<FieldView> listFields = Fields(listItem, CategoryOf(list), builder.ListFields, out string? listTitle);
        ListFieldSet? listFieldSet = list is null ? null : ListFieldSetOf(list);
        IReadOnlyList<ListFilterView> filters = Filters(listFieldSet, builder.ListFields as IListFilterDeclarations);

        return new AggregateViewModel(
            root,
            view.Configuration,
            view.Schema,
            builder.ListTitle ?? singular,
            singular,
            builder.DeclaredRoutes,
            aggregates.For(root),
            Request(getOne, RequestFactory.ForId),
            Request(list, RequestFactory.ForList),
            Request(overview, RequestFactory.ForNone),
            Request(entityOverview, RequestFactory.ForId),
            Request(audit, RequestFactory.ForId),
            Request(create, RequestFactory.ForForm),
            Request(update, RequestFactory.ForForm),
            commandViews,
            detailFields,
            listFields,
            listFieldSet,
            FormFields(create, builder, getOneResponse),
            FormFields(update, builder, getOneResponse),
            new Dictionary<SerginViewSlot, Type>(builder.Slots),
            commandViews.Any(command => command is { Role: CommandRole.Task, Task.Schedulable: true }),
            detailTitle,
            listTitle,
            filters,
            Children(requests, getOneResponse, listItem),
            getOneResponse is null ? null : ArgumentsReader(getOneResponse),
            (builder.ListFields as IListFilterDeclarations)?.SearchPlaceholder,
            ListFieldLabels(listFieldSet, list),
            listItem is null ? null : ArgumentsReader(listItem),
            listItem,
            listItem is null ? null : typeof(GeneratedListBody<>).MakeGenericType(listItem),
            create is null ? null : builder.Forms.GetValueOrDefault(create)?.DeclaredTitle,
            update is null ? null : builder.Forms.GetValueOrDefault(update)?.DeclaredTitle,
            builder.DetailOverviewIsCollapsed,
            [.. builder.Links],
            builder.ListParent,
            BelongsToOf(getOneResponse),
            createParent,
            ChildCreateOf(create, commandViews),
            treeView,
            builder.DeclaredPanelKey);
    }

    // ---- Trees ----

    private const string MoveParentProperty = nameof(IMoveCommand<,>.NewParentId);

    /// <summary>
    /// The root's tree from its <c>ITreeQuery</c>: built with no arguments, answering a collection of items that carry a
    /// <see cref="Guid"/> <c>Id</c> and a nullable <see cref="Guid"/> <c>ParentId</c>, titled by <c>Tree&lt;T&gt;(...)</c>'s
    /// <c>Title</c> or the item's first <see cref="string"/> property. When something needs the tree (a <c>Tree&lt;T&gt;(...)</c>
    /// declaration, or a shown <paramref name="move"/>), a missing or misshapen one is refused; otherwise it is null.
    /// </summary>
    private TreeView? TreeOf(Type? tree, CommandView? move)
    {
        TreeViewBuilder? declared = builder.DeclaredTree;
        bool needed = move is not null || declared is not null;
        string needer = move is not null
            ? $"{move.Request.FullName} is a Move command, whose dialog picks the new parent from {root.Name}'s tree"
            : $"Tree<{declared?.Item.Name}>() declares how {root.Name}'s tree is shown";
        string hide = move is null ? string.Empty : $", or Command<{move.Request.Name}>().Hidden() the move";

        if (tree is null)
        {
            return needed ? throw Refuse($"{needer}, but no ITreeQuery<{root.Name}> exists to read it. Add one{hide}.") : null;
        }

        Type? item = TreeItemOf(tree);

        if (declared is not null && item != declared.Item)
        {
            throw Refuse(
                $"Tree<{declared.Item.Name}>() names {declared.Item.FullName}, which is not the item of {root.Name}'s tree query "
                + $"{tree.FullName} ({item?.FullName ?? "it answers no collection"}).");
        }

        string? problem = TreeProblemOf(tree, item, declared);

        if (problem is not null)
        {
            return needed ? throw Refuse($"{needer}, but {root.Name}'s tree query {tree.FullName} does not fit: {problem}{hide}.") : null;
        }

        Func<object, object?> id = ValueObjects.UnwrappedGetter(GuidProperty(item!, "Id")!);
        Func<object, object?> parentId = ValueObjects.UnwrappedGetter(GuidProperty(item!, "ParentId")!);
        Func<object, string> title = declared?.TitleOf ?? StringReader(FirstStringProperty(item!)!);

        return new TreeView(
            Request(tree, RequestFactory.ForNone)!,
            item!,
            record => (Guid)id(record)!,
            record => parentId(record) as Guid?,
            title,
            declared?.IconOf,
            declared?.FilterPlaceholder ?? ShellTexts.Trees.FilterPlaceholder,
            declared?.EmptyText ?? ShellTexts.Trees.NothingToShow,
            declared?.PromptTitle ?? ShellTexts.Trees.SelectPrompt,
            declared?.PromptHint,
            declared?.PromptIcon ?? Icons.Material.Outlined.AccountTree,
            declared?.ChildrenTitle ?? ShellTexts.Trees.Children,
            declared?.ChildrenEmpty ?? ShellTexts.Trees.NoChildren);
    }

    // What keeps a tree query from feeding a view, or null when it fits.
    private static string? TreeProblemOf(Type tree, Type? item, TreeViewBuilder? declared)
    {
        if (!RequestFactory.IsParameterless(tree))
        {
            return "its constructor takes arguments, and a view builds it with none";
        }

        if (item is null)
        {
            return "it answers no collection of items";
        }

        if (GuidProperty(item, "Id") is null)
        {
            return $"its item {item.FullName} has no Guid Id";
        }

        if (GuidProperty(item, "ParentId") is null)
        {
            return $"its item {item.FullName} has no Guid? ParentId to place each item under its parent";
        }

        return declared?.TitleOf is null && FirstStringProperty(item) is null
            ? $"its item {item.FullName} has no string property to title it by; declare Tree<{item.Name}>(tree => tree.Title(...))"
            : null;
    }

    private static Func<object, string> StringReader(PropertyInfo property)
    {
        Func<object, object?> get = ValueObjects.UnwrappedGetter(property);

        return record => get(record) as string ?? string.Empty;
    }

    // The T of the IEnumerable<T> a tree query's response is or implements.
    private static Type? TreeItemOf(Type tree) =>
        ResponseOf(tree) is not { } response
            ? null
            : new[] { response }.Concat(response.GetInterfaces())
                .FirstOrDefault(candidate => candidate.IsGenericType && candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                ?.GetGenericArguments()[0];

    // A public property wrapping a Guid, nullable or not, or null.
    private static PropertyInfo? GuidProperty(Type item, string name)
    {
        PropertyInfo? property = item.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        Type? primitive = property is null ? null : ValueObjects.PrimitiveOf(property.PropertyType);

        return primitive == typeof(Guid) ? property : null;
    }

    private static PropertyInfo? FirstStringProperty(Type item) =>
        item.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetIndexParameters().Length == 0)
            .OrderBy(property => property.MetadataToken)
            .FirstOrDefault(property => ValueObjects.PrimitiveOf(property.PropertyType) == typeof(string));

    // ---- Parents ----

    /// <summary>
    /// What <c>BelongsTo&lt;TParent, TResponse&gt;(...)</c> declared, as the model carries it; refused beside
    /// <c>ListUnder</c> (a record is shown under one parent, by one rule) and for a response other than the GetOne
    /// query's. The parent's own model is checked once every model is built (<see cref="AggregateViewGuard.EnsureParents"/>).
    /// </summary>
    private BelongsToView? BelongsToOf(Type? getOneResponse)
    {
        if (builder.DeclaredBelongsTo is not { } declared)
        {
            return null;
        }

        if (builder.ListParent is { } listParent)
        {
            throw Refuse(
                $"BelongsTo<{declared.Parent.Name}, …>() and ListUnder<{listParent.Name}>() both name a parent of {root.Name}; a root "
                + "listed under a parent takes its trail from the list's parent, so declare one of them.");
        }

        if (declared.Response != getOneResponse)
        {
            throw Refuse(
                $"BelongsTo<{declared.Parent.Name}, {declared.Response.Name}>() reads the parent from {declared.Response.FullName}, which is "
                + $"not {root.Name}'s GetOne response ({getOneResponse?.FullName ?? "there is none"}).");
        }

        return new BelongsToView(declared.Parent, declared.ParentId, declared.ParentName);
    }

    /// <summary>
    /// The create command's property filled from the form view's <c>ParentId</c>: the one <c>Parent(...)</c> names, which must
    /// be a constructor parameter wrapping a <see cref="Guid"/>, else <c>ParentId</c> on a create command under a parent.
    /// <c>Parent(...)</c> is refused on any form but the create command's, a child's included.
    /// </summary>
    private string? CreateParentOf(Type? create, Type? update)
    {
        if (update is not null && builder.Forms.GetValueOrDefault(update)?.ParentProperty is { } onUpdate)
        {
            throw Refuse(
                $"Form<{update.Name}>(form => form.Parent(x => x.{onUpdate})) names a parent on the update form; only a create form is "
                + "given its parent's id. Remove the Parent(...).");
        }

        if (builder.Children.Values.SelectMany(child => child.Forms.Values).FirstOrDefault(form => form.ParentProperty is not null) is { } childForm)
        {
            throw Refuse(
                $"Form<{childForm.Command.Name}>(form => form.Parent(x => x.{childForm.ParentProperty})) names a parent on a child entity's "
                + "form, whose root is its route's own id. Remove the Parent(...).");
        }

        if (create is null)
        {
            return null;
        }

        if (builder.Forms.GetValueOrDefault(create)?.ParentProperty is not { } declared)
        {
            return CommandTypes.TargetOf(create)?.Parent is null ? null : nameof(IUnderParent<,>.ParentId);
        }

        ParameterInfo? parameter = ConstructorOf(create).GetParameters().FirstOrDefault(candidate => candidate.Name == declared);

        if (parameter is null)
        {
            throw Refuse(
                $"Form<{create.Name}>(form => form.Parent(x => x.{declared})) names {declared}, which is no parameter of "
                + $"{create.FullName}'s constructor, so the form could not fill it.");
        }

        if (ValueObjects.PrimitiveOf(parameter.ParameterType) != typeof(Guid))
        {
            throw Refuse(
                $"Form<{create.Name}>(form => form.Parent(x => x.{declared})) names a parameter of {parameter.ParameterType.FullName}, "
                + "which wraps no Guid; the parent is given as a Guid id.");
        }

        return declared;
    }

    /// <summary>
    /// The self-parented create action: the create command, drawn Secondary, on a root whose create command is under the
    /// root itself and that has a create route to link to; null otherwise, or when the create command is hidden.
    /// </summary>
    private CommandView? ChildCreateOf(Type? create, IReadOnlyCollection<CommandView> commandViews)
    {
        if (create is null || builder.DeclaredRoutes.Create is null || CommandTypes.TargetOf(create)?.Parent != root)
        {
            return null;
        }

        CommandView command = commandViews.Single(candidate => candidate.Request == create);

        return command.Hidden ? null : command with { Kind = SerginActionKind.Secondary };
    }

    // ---- Children ----

    /// <summary>One view model per child entity the root's typed requests name, by type name; a declared child no request names is refused.</summary>
    private IReadOnlyList<ChildViewModel> Children(Type[] requests, Type? getOneResponse, Type? listItem)
    {
        Dictionary<Type, List<Type>> byChild = [];

        foreach (Type request in requests)
        {
            foreach (Type child in AggregateTargets.ChildrenNamedBy(request, CommandTypes.TargetOf(request)!).Distinct())
            {
                if (!byChild.TryGetValue(child, out List<Type>? named))
                {
                    byChild[child] = named = [];
                }

                named.Add(request);
            }
        }

        if (builder.Children.Keys.FirstOrDefault(child => !byChild.ContainsKey(child)) is { } unknown)
        {
            throw Refuse(
                $"Child<{unknown.Name}>() names {unknown.FullName}, which is no child entity of {root.Name}: "
                + $"none of {root.Name}'s typed requests names it as its child.");
        }

        ChildViewModelJoin join = new(this, getOneResponse, listItem);

        return [.. byChild.Keys.OrderBy(child => child.FullName, StringComparer.Ordinal).Select(child => join.Build(child, [.. byChild[child]]))];
    }

    // Every public property's compiled, unwrapping reader, made once; a read fills a fresh bag.
    internal static Func<object, IReadOnlyDictionary<string, object?>> ArgumentsReader(Type record)
    {
        (string Name, Func<object, object?> Get)[] readers =
        [
            .. record.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.GetIndexParameters().Length == 0)
                .Select(property => (property.Name, ValueObjects.UnwrappedGetter(property))),
        ];

        return value =>
        {
            Dictionary<string, object?> arguments = new(readers.Length, StringComparer.Ordinal);

            foreach ((string name, Func<object, object?> get) in readers)
            {
                arguments[name] = get(value);
            }

            return arguments;
        };
    }

    internal static ViewRequest<TBuild>? Request<TBuild>(Type? request, Func<Type, TBuild> build)
        where TBuild : Delegate =>
        request is null ? null : new ViewRequest<TBuild>(request, RequestInvoker.For(request), build(request));

    internal DeclaredView View => view;

    internal InvalidOperationException Refuse(string problem) =>
        new($"Aggregate view configuration {view.Configuration.FullName}: {problem}");

    internal Type? Single(Type[] requests, Type openInterface)
    {
        Type[] found = [.. requests.Where(request => Implements(request, openInterface))];

        if (found.Length > 1)
        {
            throw Refuse(
                $"{root.Name} has more than one {openInterface.Name[..openInterface.Name.IndexOf('`', StringComparison.Ordinal)]} "
                + $"({string.Join(", ", found.Select(type => type.FullName))}); a generated view needs exactly one.");
        }

        return found.FirstOrDefault();
    }

    internal TextCategory? CategoryOf(Type? request) =>
        (request is null ? null : commands.CategoryOf(request)) ?? aggregates.TextsOf(root);

    // ---- Commands ----

    /// <summary>
    /// The actions among <paramref name="requests"/>: the commands whose role is the root's, or a child's when
    /// <paramref name="child"/>. <paramref name="records"/> are the records a <c>DisabledWhen</c> may read;
    /// <paramref name="getOneResponse"/> is the root's GetOne response, which an inline set-property command edits a
    /// property of and a value form is prefilled from.
    /// </summary>
    internal IEnumerable<CommandView> Commands(
        IEnumerable<Type> requests,
        ViewDeclarationBuilder declarations,
        TextDefinition singular,
        bool child,
        IReadOnlyCollection<Type?> records,
        Type? getOneResponse = null)
    {
        Type[] candidates = [.. requests.Where(type => !CommandTypes.IsSystem(type) && IsCommand(type) && RoleOf(type, child) is not null)];

        foreach (Type request in candidates)
        {
            if (RoleOf(request, child) is not { } role)
            {
                continue;
            }

            // Refused here, naming the configuration, before RequestFactory would refuse it without.
            _ = ConstructorOf(request);
            declarations.Commands.TryGetValue(request, out CommandViewBuilder? declared);
            SerginEditMode mode = declared?.DeclaredEditMode ?? SerginEditMode.Dialog;
            bool hidden = declared?.IsHidden ?? false;
            AggregateViewGuard.EnsureEditable(view, request, role, child, mode, hidden, getOneResponse, declarations.DetailFields, builder.Slots);

            if (declared?.DisabledRecord is { } disabledRecord)
            {
                AggregateViewGuard.EnsureDisabledRecord(view, request, nameof(CommandViewBuilder<IBaseCommand>.DisabledWhen), disabledRecord, records);
            }

            if (declared?.AppliesRecord is { } appliesRecord)
            {
                AggregateViewGuard.EnsureDisabledRecord(view, request, nameof(CommandViewBuilder<IBaseCommand>.AppliesWhen), appliesRecord, records);
            }

            if (declared?.IsConfirmDeclared == true)
            {
                AggregateViewGuard.EnsureConfirmAsked(view, request, role, child);
            }

            if (declared?.IsConfirmDeleteDeclared == true)
            {
                AggregateViewGuard.EnsureConfirmDeleteOnDelete(view, request, role, child);
            }

            Func<object, bool>? appliesWhen = AppliesWhenOf(request, declared, declarations, candidates, hidden, child);

            CommandSettings settings = commands.For(request);
            bool task = role is CommandRole.Task or CommandRole.CollectionTask;
            AggregateViewGuard.EnsurePageRoute(view, request, task, mode, declared?.DeclaredPageRoute, hidden);
            IReadOnlyList<FormFieldView> taskFields = task && !hidden ? TaskFieldsOf(request, settings, declarations, getOneResponse) : [];
            FormFieldView? valueField = role == CommandRole.SetProperty && !child && !hidden ? ValueFieldOf(request, declarations, getOneResponse) : null;
            IReadOnlyList<FormFieldView> confirmFields = role == CommandRole.Delete && !child && !hidden ? ConfirmFieldsOf(request, declarations, getOneResponse) : [];
            bool shownMove = role == CommandRole.Move && !child && !hidden;
            FieldText? moveParentField = shownMove ? MoveParentFieldOf(request) : null;
            (TextDefinition? defaultLabel, string? defaultIcon) = DefaultsOf(role);

            // A set-property command is named by the value it sets, unless it declares a verb (Rename).
            TextDefinition? label = declared?.DeclaredLabel ?? defaultLabel ?? valueField?.Label.Label;

            if (label is null && !hidden)
            {
                throw Refuse(
                    $"{request.FullName} is a {role} command with no default label. Declare one with "
                    + $"Command<{request.Name}>().Label(...), or Hidden() it.");
            }

            // A hidden task still names its runs on the task pages. Without a label it would fall back to the root's
            // singular, so every hidden task of the root would show by the same name.
            if (label is null && task)
            {
                throw Refuse(
                    $"{request.FullName} is a hidden {role} command with no label. The task pages name its runs by it. "
                    + $"Declare one with Command<{request.Name}>().Hidden().Label(...).");
            }

            yield return new CommandView(
                request,
                role,
                label ?? singular,
                declared?.DeclaredIcon ?? defaultIcon,
                declared?.DeclaredKind ?? KindOf(role),
                settings.RequiredPermissions,
                settings.PermissionScope == PermissionScope.Any,
                settings.RequiresExpectedVersion,
                settings.Task,
                CommandTypes.IsSelectable(request),
                declared?.DeclaredSucceededText,
                declared?.ConfirmTitle,
                declared?.ConfirmText,
                hidden,
                [.. declared?.MenuItems ?? []],
                RequestInvoker.For(request),
                !child && RequestFactory.IsIdOnly(request) ? RequestFactory.ForId(request) : null,
                declared?.DeclaredBulkSucceededText,
                declared?.ConfirmManyTitle,
                declared?.ConfirmManyText,
                mode,
                declared?.DeclaredDisabledWhen,
                declared?.DeclaredDisabledReason,
                child && RequestFactory.IsChildIdOnly(request) ? RequestFactory.ForChildId(request) : null,
                valueField,
                valueField is null && confirmFields.Count == 0 ? null : RequestFactory.ForForm(request),
                appliesWhen,
                declared?.ConfirmLabel,
                shownMove ? RequestFactory.ForMove(request) : null,
                moveParentField,
                task ? TaskBuilderOf(request) : null)
            {
                ConfirmFields = confirmFields,
                TaskFields = taskFields,
                PageRoute = task && mode == SerginEditMode.Page ? declared?.DeclaredPageRoute : null,
            };
        }
    }

    /// <summary>
    /// A shown task's arguments as form fields: its constructor's parameters beyond its target and the ones its configuration
    /// marks <c>NotShown</c>. A <c>NotShown</c> one no form could fill (neither a declared default nor nullable) is refused,
    /// naming the task, since every start and every run item builds the task from what the form gave.
    /// </summary>
    private IReadOnlyList<FormFieldView> TaskFieldsOf(Type request, CommandSettings settings, ViewDeclarationBuilder declarations, Type? getOneResponse)
    {
        IReadOnlyList<FormFieldView> fields = FormFields(request, declarations, getOneResponse);
        IReadOnlySet<string> declaredByType = CommandTypes.InterfaceMemberNames(request);
        NullabilityInfoContext nullability = new();
        string[] unbuildable =
        [
            .. ConstructorOf(request)
                .GetParameters()
                .Where(parameter => !declaredByType.Contains(parameter.Name!)
                    && fields.All(field => field.Name != parameter.Name)
                    && !parameter.HasDefaultValue
                    && !IsNullable(parameter, nullability))
                .Select(parameter => parameter.Name!),
        ];

        AggregateViewGuard.EnsureTaskArgumentsBuildable(view, request, settings.Task?.Name, unbuildable);

        return fields;
    }

    private static bool IsNullable(ParameterInfo parameter, NullabilityInfoContext nullability) =>
        Nullable.GetUnderlyingType(parameter.ParameterType) is not null
        || !parameter.ParameterType.IsValueType && nullability.Create(parameter).WriteState == NullabilityState.Nullable;

    /// <summary>A task built from the record's id (none for a task over the collection) and its arguments by name.</summary>
    private static Func<Guid?, IReadOnlyDictionary<string, object?>, ITaskCommand> TaskBuilderOf(Type request)
    {
        Func<Guid, IReadOnlyDictionary<string, object?>, object> build = RequestFactory.ForForm(request);

        return (id, values) => (ITaskCommand)build(id ?? Guid.Empty, values);
    }

    /// <summary>
    /// A shown move's parent picker label: the <c>NewParentId</c> field text in the command's category. Refused when its
    /// constructor is not <c>(Id, NewParentId)</c>, which the dialog builds it from, or when the field text is missing.
    /// </summary>
    private FieldText MoveParentFieldOf(Type request)
    {
        if (!RequestFactory.IsMove(request))
        {
            throw Refuse(
                $"{request.FullName} is a Move command, which a generated view sends from the record's id and the new parent's id, "
                + $"but its constructor is ({string.Join(", ", ConstructorOf(request).GetParameters().Select(parameter => parameter.Name))}), "
                + $"not (Id, NewParentId). Give it that constructor, or Command<{request.Name}>().Hidden() it.");
        }

        TextCategory? category = commands.CategoryOf(request);

        return (category is null ? null : texts.FindField(category, MoveParentProperty)) ?? throw Refuse(
            $"{request.FullName}.{MoveParentProperty} labels the Move dialog's parent picker, but has no FieldText in "
            + $"{category?.Prefix ?? "any category"}. Declare one, or Command<{request.Name}>().Hidden() the command.");
    }

    /// <summary>
    /// The values a root's delete asks for in its confirm: none for an id-only delete; for one whose constructor is the
    /// <c>Id</c> and further values, each of those as a form field. A further value marked <c>NotShown</c> is refused, as the
    /// dialog could not fill it; a constructor without exactly one <c>Id</c> is left to the id-only refusal.
    /// </summary>
    private IReadOnlyList<FormFieldView> ConfirmFieldsOf(Type request, ViewDeclarationBuilder declarations, Type? getOneResponse)
    {
        if (RequestFactory.IsIdOnly(request))
        {
            return [];
        }

        ParameterInfo[] parameters = ConstructorOf(request).GetParameters();

        if (parameters.Count(parameter => string.Equals(parameter.Name, "Id", StringComparison.OrdinalIgnoreCase)) != 1)
        {
            return [];
        }

        IReadOnlyList<FormFieldView> fields = FormFields(request, declarations, getOneResponse);
        string[] unshown =
        [
            .. parameters
                .Where(parameter => !string.Equals(parameter.Name, "Id", StringComparison.OrdinalIgnoreCase))
                .Select(parameter => parameter.Name!)
                .Where(name => fields.All(field => field.Name != name)),
        ];

        if (unshown.Length > 0)
        {
            AggregateViewGuard.RefuseUnshownConfirmValues(view, request, unshown);
        }

        return fields;
    }

    /// <summary>
    /// When <paramref name="request"/> is offered: its own <c>AppliesWhen</c>, or the negation of its <c>IReverseOf</c>
    /// partner's; null for a command that declares none and has no pair. The two commands of a root's pair declare it on
    /// exactly one (a hidden command is not offered, so a pair with one needs none). A child's pair declares none, which
    /// <see cref="ChildViewModelJoin"/> checks: child views do not apply it, so both commands are offered.
    /// </summary>
    private Func<object, bool>? AppliesWhenOf(
        Type request, CommandViewBuilder? declared, ViewDeclarationBuilder declarations, Type[] candidates, bool hidden, bool child)
    {
        Type? partner = ReversePartnerOf(request, candidates);

        if (partner is null || child)
        {
            return declared?.DeclaredAppliesWhen;
        }

        declarations.Commands.TryGetValue(partner, out CommandViewBuilder? partnerDeclared);
        bool declaredHere = declared?.DeclaredAppliesWhen is not null;
        bool declaredThere = partnerDeclared?.DeclaredAppliesWhen is not null;

        if (!hidden && !(partnerDeclared?.IsHidden ?? false))
        {
            AggregateViewGuard.EnsureReversePair(view, request, partner, declaredHere, declaredThere);
        }

        return declaredHere ? declared!.DeclaredAppliesWhen : partnerDeclared?.DeclaredPartnerAppliesWhen;
    }

    /// <summary>The other command of an <c>IReverseOf</c> pair among <paramref name="candidates"/>, whichever side declares it; null with none.</summary>
    internal static Type? ReversePartnerOf(Type request, IReadOnlyCollection<Type> candidates) =>
        candidates.FirstOrDefault(other => other != request && (Reverses(request, other) || Reverses(other, request)));

    private static bool Reverses(Type reverse, Type reversed) =>
        reverse.GetInterfaces().Any(contract =>
            contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IReverseOf<>) && contract.GetGenericArguments()[0] == reversed);

    /// <summary>
    /// A root set-property command's one value as a form field (the guard refused any constructor but <c>(Id, value)</c>);
    /// refused when the configuration marked that value <c>NotShown</c>, which leaves the command nothing to edit.
    /// </summary>
    private FormFieldView ValueFieldOf(Type request, ViewDeclarationBuilder declarations, Type? getOneResponse) =>
        FormFields(request, declarations, getOneResponse) is [{ } only]
            ? only
            : throw Refuse(
                $"{request.FullName} is a set-property command whose one value is not shown (NotShown in its configuration), so a "
                + $"generated view has nothing to edit. Show it, or Command<{request.Name}>().Hidden() the command.");

    /// <summary>The role of a command on the root itself or, when <paramref name="child"/>, on a child entity; null for another effect.</summary>
    private static CommandRole? RoleOf(Type request, bool child)
    {
        IReadOnlyList<Type> effects = CommandTypes.EffectsOf(request);

        return child
            ? effects switch
            {
                _ when effects.Contains(typeof(IAddChildCommand<,,,>)) => CommandRole.AddChild,
                _ when effects.Contains(typeof(IRemoveChildCommand<,,,>)) => CommandRole.RemoveChild,
                _ when effects.Contains(typeof(IUpdateCommand<,,,>)) => CommandRole.Update,
                _ when effects.Contains(typeof(ITransitionCommand<,,,>)) => CommandRole.Transition,
                _ when effects.Contains(typeof(ISetPropertyCommand<,,,>)) => CommandRole.SetProperty,
                _ => null,
            }
            : effects switch
            {
                _ when effects.Contains(typeof(ICreateCommand<,>)) => CommandRole.Create,
                _ when effects.Contains(typeof(IUpdateCommand<,>)) => CommandRole.Update,
                _ when effects.Contains(typeof(IDeleteCommand<,>)) => CommandRole.Delete,
                _ when effects.Contains(typeof(ITransitionCommand<,>)) => CommandRole.Transition,
                _ when effects.Contains(typeof(ITaskCommand<,>)) => CommandRole.Task,
                _ when effects.Contains(typeof(ITaskCommand<>)) => CommandRole.CollectionTask,
                _ when effects.Contains(typeof(ISetPropertyCommand<,>)) => CommandRole.SetProperty,
                _ when effects.Contains(typeof(IMoveCommand<,>)) => CommandRole.Move,
                _ => null,
            };
    }

    private static (TextDefinition? Label, string? Icon) DefaultsOf(CommandRole role) => role switch
    {
        CommandRole.Create => (CommonTexts.Create, Icons.Material.Filled.Add),
        CommandRole.Update => (CommonTexts.Edit, Icons.Material.Outlined.Edit),
        CommandRole.Delete => (CommonTexts.Delete, Icons.Material.Outlined.Delete),
        CommandRole.AddChild => (CommonTexts.Add, Icons.Material.Filled.Add),
        CommandRole.RemoveChild => (CommonTexts.Remove, Icons.Material.Outlined.Delete),
        _ => (null, null),
    };

    private static SerginActionKind KindOf(CommandRole role) => role switch
    {
        CommandRole.Create or CommandRole.AddChild => SerginActionKind.Primary,
        CommandRole.Delete or CommandRole.RemoveChild => SerginActionKind.Danger,
        _ => SerginActionKind.Secondary,
    };

    // ---- Fields ----

    internal IReadOnlyList<FieldView> Fields(Type? record, TextCategory? category, FieldSetBuilder? declared, out string? title)
    {
        title = declared?.TitleProperty;

        if (record is null)
        {
            return [];
        }

        PropertyInfo[] properties =
        [
            .. record.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.GetIndexParameters().Length == 0)
                .OrderBy(property => property.MetadataToken),
        ];

        List<FieldView> fields = [];

        for (int index = 0; index < properties.Length; index++)
        {
            PropertyInfo property = properties[index];
            FieldOverride? named = declared?.Overrides.GetValueOrDefault(property.Name);

            if (LabelOf(record, property.Name, category, named) is not { } label)
            {
                continue;
            }

            bool hidden = named?.Hidden ?? (IsGuid(property.PropertyType) || property.Name == "Id");

            fields.Add(new FieldView(
                property.Name,
                label,
                ValueObjects.UnwrappedGetter(property),
                named?.Href,
                named?.Component,
                hidden,
                named?.Order ?? index,
                named?.Format,
                named?.FormatPlaceholder ?? "Value",
                ValueTextsOf(record, property, category, named, hidden),
                named?.WhenEmpty));

            // A string, or a value object wrapping one: the record's name as stored.
            title ??= ValueObjects.PrimitiveOf(property.PropertyType) == typeof(string) ? property.Name : null;
        }

        return [.. fields.OrderBy(field => field.Order)];
    }

    /// <summary>
    /// What a shown enum or bool property's values read as: an enum's declared value texts, every member of which must
    /// have one; a bool's <c>BoolTexts(...)</c>, else Yes and No. Null for any other property.
    /// </summary>
    private IReadOnlyDictionary<object, TextDefinition>? ValueTextsOf(Type record, PropertyInfo property, TextCategory? category, FieldOverride? named, bool hidden)
    {
        Type? primitive = ValueObjects.PrimitiveOf(property.PropertyType);
        primitive = primitive is null ? null : Nullable.GetUnderlyingType(primitive) ?? primitive;

        if (primitive == typeof(bool))
        {
            (TextDefinition whenTrue, TextDefinition whenFalse) = named?.BoolTexts ?? (ShellTexts.Values.Yes, ShellTexts.Values.No);

            return new Dictionary<object, TextDefinition> { [true] = whenTrue, [false] = whenFalse };
        }

        if (primitive is not { IsEnum: true })
        {
            return null;
        }

        IReadOnlyDictionary<object, TextDefinition> declared = category is null ? new Dictionary<object, TextDefinition>() : texts.ValueTextsOf(category, primitive);

        if (!hidden)
        {
            foreach (object member in Enum.GetValues(primitive))
            {
                if (!declared.ContainsKey(member))
                {
                    throw Refuse(
                        $"{record.FullName}.{property.Name} is shown but {primitive.Name}.{member} has no value text in "
                        + $"{category?.Prefix ?? "any category"}; declare one with Values(...) in the texts class, or hide the field.");
                }
            }
        }

        return declared;
    }

    /// <summary>The property's label: the one the configuration declared, else its field text's; a property the configuration names to show must have one.</summary>
    private TextDefinition? LabelOf(Type record, string property, TextCategory? category, FieldOverride? named)
    {
        TextDefinition? label = named?.Label ?? (category is null ? null : texts.FindField(category, property))?.Label;

        if (label is null && named is { Hidden: false })
        {
            throw Refuse(
                $"Field(x => x.{property}) on {record.FullName} names a property with no FieldText in "
                + $"{category?.Prefix ?? "any category (the root declares no Texts(...))"}; declare one, give it Label(...), or Hidden() it.");
        }

        return label;
    }

    private static bool IsGuid(Type type) => (Nullable.GetUnderlyingType(type) ?? type) == typeof(Guid);

    internal static ListFieldSet? ListFieldSetOf(Type listQuery)
    {
        const BindingFlags members = BindingFlags.Public | BindingFlags.Static;

        return listQuery.Assembly.GetTypes()
            .Where(type => type is { IsAbstract: true, IsSealed: true, IsGenericTypeDefinition: false } && type.Namespace == listQuery.Namespace)
            .SelectMany(type => type.GetProperties(members)
                .Where(property => property.PropertyType == typeof(ListFieldSet))
                .Select(property => property.GetValue(null)))
            .OfType<ListFieldSet>()
            .FirstOrDefault();
    }

    // ---- Filters ----

    private IReadOnlyList<ListFilterView> Filters(ListFieldSet? set, IListFilterDeclarations? declared)
    {
        IReadOnlyDictionary<string, Type> components = declared?.FilterComponents ?? new Dictionary<string, Type>();

        if (components.Keys.FirstOrDefault(id => set?.Find(id) is not { } field || !IsConfigurable(field)) is { } unknown)
        {
            throw Refuse(
                $"Filter(\"{unknown}\", ...) names no Identifier field, and no Text field with the equals filter mode, of {root.Name}'s list field set.");
        }

        if (set is null)
        {
            return [];
        }

        return
        [
            .. set.Fields
                .Where(field => field.Kind == ListFieldKind.Identifier && field.FilterModes.Count > 0
                    || field.Kind == ListFieldKind.Text && components.ContainsKey(field.Id))
                .Select(field => FilterOf(set, field, components.GetValueOrDefault(field.Id))),
        ];
    }

    // A configured component may stand for an Identifier field, or for a Text field filtered with equals (a value the
    // component picks, sent as text).
    private static bool IsConfigurable(ListField field) =>
        field.Kind == ListFieldKind.Identifier || field.Kind == ListFieldKind.Text && field.FilterModes.Contains(FilteringType.equals);

    private ListFilterView FilterOf(ListFieldSet set, ListField field, Type? component)
    {
        if (component is not null)
        {
            return new ListFilterView(field, component, null, null, null);
        }

        if (targets.RootByName(field.Id) is { } target && targets.IsListed(target))
        {
            return new ListFilterView(field, null, target, null, null, OptionsOf(field, () => PickerOptions.ForRoot(ListQueryOf(target))));
        }

        if (targets.ChildByName(field.Id) is { } child
            && targets.IsListed(child.Root, child.Child)
            && set.Find(AggregateTargets.FilterIdOf(child.Root)) is { Kind: ListFieldKind.Identifier } parent)
        {
            (Type childList, Type rootId) = ChildListQueryOf(child.Root, child.Child);

            return new ListFilterView(
                field, null, child.Root, child.Child, parent.Id, OptionsOf(field, () => PickerOptions.ForChild(childList, rootId)));
        }

        throw Refuse(
            $"the {root.Name} list's Identifier filter '{field.Id}' names no root or child entity (<name>Id names one called "
            + "<Name>, and it needs an IListOf<Name> query for its options; a child also needs an IChildListOf query, its root's list and the filter named after its root). Give it a picker with List(list => list.Filter(...)).");
    }

    // A picker whose list query a view cannot build or read is refused at start, naming the filter.
    private PickerOptions OptionsOf(ListField field, Func<PickerOptions> make)
    {
        try
        {
            return make();
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException(
                $"Aggregate view configuration {view.Configuration.FullName}: the {root.Name} list's filter '{field.Id}' cannot load its options. "
                + $"{exception.Message} Give it a picker with List(list => list.Filter(...)).",
                exception);
        }
    }

    // The target is listed (AggregateTargets.IsListed), so its list query is among the request types.
    private Type ListQueryOf(Type target) =>
        commands.RequestTypes
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .First(request => typeof(IListOf<>).MakeGenericType(target).IsAssignableFrom(request));

    private (Type Query, Type RootId) ChildListQueryOf(Type childRoot, Type child) =>
        commands.RequestTypes
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .SelectMany(request => request.GetInterfaces()
                .Where(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IChildListOf<,,>))
                .Select(contract => (Request: request, Arguments: contract.GetGenericArguments())))
            .Where(candidate => candidate.Arguments[0] == childRoot && candidate.Arguments[2] == child)
            .Select(candidate => (candidate.Request, candidate.Arguments[1]))
            .First();

    // Each list field's field text in the list query's category, matched as FieldTextGuard matches it (ignoring case).
    private Dictionary<string, FieldText> ListFieldLabels(ListFieldSet? set, Type? list)
    {
        Dictionary<string, FieldText> labels = new(StringComparer.Ordinal);

        if (set is null || CategoryOf(list) is not { } category)
        {
            return labels;
        }

        IReadOnlyList<FieldText> fields = texts.FieldsOf(category);

        foreach (ListField field in set.Fields)
        {
            if (fields.FirstOrDefault(text => string.Equals(text.PropertyName, field.Id, StringComparison.OrdinalIgnoreCase)) is { } label)
            {
                labels[field.Id] = label;
            }
        }

        return labels;
    }

    // ---- Forms ----

    internal IReadOnlyList<FormFieldView> FormFields(Type? command, ViewDeclarationBuilder declarations, Type? getOneResponse)
    {
        if (command is null)
        {
            return [];
        }

        FormViewBuilder? declared = declarations.Forms.GetValueOrDefault(command);
        IReadOnlySet<string> declaredByType = CommandTypes.InterfaceMemberNames(command);
        IReadOnlySet<string> hidden = commands.HiddenProperties(command);

        ParameterInfo[] shown =
        [
            .. ConstructorOf(command)
                .GetParameters()
                .Where(parameter => !declaredByType.Contains(parameter.Name!) && !hidden.Contains(parameter.Name!)),
        ];

        // The parent property is filled from the form view's ParentId, never rendered.
        if (declared?.ParentProperty is { } parentProperty)
        {
            shown = [.. shown.Where(parameter => parameter.Name != parentProperty)];
        }

        IEnumerable<string> pickerNames = declared?.ChildPickers.Keys ?? Enumerable.Empty<string>();

        if (pickerNames.FirstOrDefault(name => shown.All(parameter => parameter.Name != name)) is { } unknown)
        {
            throw Refuse($"ChildPicker(x => x.{unknown}) on {command.FullName} names no shown field of its form.");
        }

        IEnumerable<string> overrideNames = declared?.FieldOverrides.Keys ?? Enumerable.Empty<string>();

        if (overrideNames.FirstOrDefault(name => shown.All(parameter => parameter.Name != name)) is { } unknownField)
        {
            throw Refuse($"Field(x => x.{unknownField}) on the form of {command.FullName} names no shown field of its form.");
        }

        return
        [
            .. shown.Select(parameter => FormFieldOf(
                command,
                parameter,
                declared?.ChildPickers.GetValueOrDefault(parameter.Name!),
                getOneResponse,
                declared?.FieldOverrides.GetValueOrDefault(parameter.Name!)) with
            {
                Default = DeclaredDefaultOf(parameter),
            }),
        ];
    }

    // A parameter's declared default as the value its input starts from; null without one (or with a null default).
    private static object? DeclaredDefaultOf(ParameterInfo parameter) =>
        parameter.HasDefaultValue && parameter.DefaultValue is not (null or DBNull or Missing) ? parameter.DefaultValue : null;

    private FormFieldView FormFieldOf(
        Type command, ParameterInfo parameter, ChildPickerDeclaration? picker, Type? getOneResponse, FormFieldOverride? overridden)
    {
        string name = parameter.Name!;
        TextCategory? category = commands.CategoryOf(command);
        FieldText declaredLabel = (category is null ? null : texts.FindField(category, name)) ?? throw Refuse(
            $"{command.FullName}.{name} is a form field with no FieldText in {category?.Prefix ?? "any category"}.");
        FieldText label = overridden?.Label is { } replaced ? declaredLabel with { Label = replaced } : declaredLabel;

        // A component edits the value as it is: no generated input, so no primitive is needed (a collection is allowed).
        if (overridden?.Component is { } component)
        {
            return new FormFieldView(
                name,
                label,
                parameter.ParameterType,
                FormInputKind.Component,
                null,
                null,
                null,
                ValueObjects.PrimitiveOf(parameter.ParameterType),
                Component: component);
        }

        if (picker is not null)
        {
            return ChildPickerOf(command, parameter, label, picker, getOneResponse);
        }

        Type primitive = ValueObjects.PrimitiveOf(parameter.ParameterType) ?? throw Refuse(
            $"{command.FullName}.{name} is of {parameter.ParameterType.FullName}, which wraps no single value a form can edit.");

        FormInputKind? kind = primitive switch
        {
            _ when primitive == typeof(string) => FormInputKind.Text,
            _ when primitive == typeof(bool) => FormInputKind.Switch,
            _ when ValueObjects.IsNumber(primitive) => FormInputKind.Number,
            _ when ValueObjects.IsDate(primitive) => FormInputKind.Date,
            _ when primitive.IsEnum => FormInputKind.Select,
            _ => null,
        };

        if (kind is { } simple)
        {
            IReadOnlyList<object>? values = simple == FormInputKind.Select ? [.. Enum.GetValues(primitive).Cast<object>()] : null;
            IReadOnlyDictionary<object, TextDefinition>? valueTexts = simple == FormInputKind.Select && category is not null && texts.ValueTextsOf(category, primitive) is { Count: > 0 } declared
                ? declared
                : null;

            return new FormFieldView(name, label, parameter.ParameterType, simple, null, null, null, primitive, EnumValues: values, ValueTexts: valueTexts);
        }

        if (primitive != typeof(Guid))
        {
            throw Refuse($"{command.FullName}.{name} is of {primitive.FullName}, which no generated input edits.");
        }

        Type pickerRoot = PickerRootOf(command, parameter);

        if (!targets.IsListed(pickerRoot))
        {
            throw Refuse(
                $"{command.FullName}.{name} is the id of {pickerRoot.Name}, which has no IListOf<{pickerRoot.Name}> query to supply "
                + "the picker's options.");
        }

        return new FormFieldView(
            name,
            label,
            parameter.ParameterType,
            FormInputKind.Picker,
            pickerRoot,
            null,
            null,
            primitive,
            FormOptionsOf(command, name, () => PickerOptions.ForRoot(ListQueryOf(pickerRoot))));
    }

    /// <summary>
    /// The root a typed id field offers: the root whose id type it is, else the root its name names. A child entity's
    /// id, by type or name, needs a <c>ChildPicker(...)</c>.
    /// </summary>
    private Type PickerRootOf(Type command, ParameterInfo parameter)
    {
        Type type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
        string name = parameter.Name!;

        if ((type == typeof(Guid) ? null : targets.RootByIdType(type)) is { } byType)
        {
            return byType;
        }

        if (targets.ChildByIdType(type) is { } childByType)
        {
            throw ChildNeedsPicker(command, name, childByType);
        }

        if (targets.RootByName(name) is { } byName)
        {
            return byName;
        }

        if (targets.ChildByName(name) is { } childByName)
        {
            throw ChildNeedsPicker(command, name, childByName);
        }

        throw Refuse(
            $"{command.FullName}.{name} is a typed id that names no root or child entity: its type is no root's id type, and "
            + "no root or child is called after the field (<Name>Id names <Name>).");
    }

    private InvalidOperationException ChildNeedsPicker(Type command, string name, (Type Child, Type Root) child) =>
        Refuse(
            $"{command.FullName}.{name} is the id of the child entity {child.Child.Name} of {child.Root.Name}. Declare its picker with "
            + $"Form<{command.Name}>(form => form.ChildPicker<{child.Root.Name}, TResponse>(x => x.{name}, record => ...)).");

    private FormFieldView ChildPickerOf(
        Type command, ParameterInfo parameter, FieldText label, ChildPickerDeclaration picker, Type? getOneResponse)
    {
        Type type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
        string name = parameter.Name!;

        (Type Child, Type Root) child = targets.ChildByIdType(type) ?? targets.ChildByName(name) ?? throw Refuse(
            $"ChildPicker(x => x.{name}) on {command.FullName} names a field that is no child entity's id.");

        if (child.Root != picker.ParentRoot)
        {
            throw Refuse(
                $"ChildPicker<{picker.ParentRoot.Name}, …>(x => x.{name}) on {command.FullName}: {child.Child.Name} is a child of "
                + $"{child.Root.Name}, not of {picker.ParentRoot.Name}.");
        }

        if (!targets.IsListed(child.Root, child.Child))
        {
            throw Refuse(
                $"ChildPicker<{picker.ParentRoot.Name}, …>(x => x.{name}) on {command.FullName}: the picker needs an "
                + $"IListOf<{child.Root.Name}> query for the parent and an IChildListOf<{child.Root.Name}, …, {child.Child.Name}> query for its options.");
        }

        if (getOneResponse is not null && picker.Response != getOneResponse)
        {
            throw Refuse(
                $"ChildPicker<…, {picker.Response.Name}>(x => x.{name}) on {command.FullName} reads the parent from "
                + $"{picker.Response.FullName}, which is not {root.Name}'s GetOne response {getOneResponse.FullName}.");
        }

        (Type childList, Type rootId) = ChildListQueryOf(child.Root, child.Child);

        return new FormFieldView(
            name,
            label,
            parameter.ParameterType,
            FormInputKind.ChildPicker,
            child.Child,
            child.Root,
            picker.ParentFromRecord,
            typeof(Guid),
            FormOptionsOf(command, name, () => PickerOptions.ForChild(childList, rootId)),
            FormOptionsOf(command, name, () => PickerOptions.ForRoot(ListQueryOf(child.Root))),
            ParentLabelOf(command, name, child.Root),
            picker.ParentFirst ?? ShellTexts.Forms.SelectParentFirst);
    }

    // The parent select's label: the <Parent>Id field text of the command's category, else the parent root's name.
    private FormParentLabel ParentLabelOf(Type command, string name, Type parentRoot)
    {
        TextCategory? category = commands.CategoryOf(command);

        if ((category is null ? null : texts.FindField(category, $"{parentRoot.Name}Id")) is { } field)
        {
            return new FormParentLabel(field.Label, field.Placeholder);
        }

        TextDefinition parentName = aggregates.NameOf(parentRoot) ?? throw Refuse(
            $"ChildPicker(x => x.{name}) on {command.FullName}: its parent select has no label. Declare a {parentRoot.Name}Id "
            + $"FieldText in {category?.Prefix ?? "the command's category"}, or Named(...) on {parentRoot.Name}'s aggregate feature configuration.");

        return new FormParentLabel(parentName, null);
    }

    // A picker whose list query a form cannot build or read is refused at start, naming the field.
    private PickerOptions FormOptionsOf(Type command, string name, Func<PickerOptions> make)
    {
        try
        {
            return make();
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException(
                $"Aggregate view configuration {view.Configuration.FullName}: the form field {command.FullName}.{name} cannot load its options. "
                + exception.Message,
                exception);
        }
    }

    // ---- Request shapes ----

    /// <summary>The one public constructor a view builds <paramref name="request"/> with; refused, naming it, when it has none or several.</summary>
    internal ConstructorInfo ConstructorOf(Type request)
    {
        ConstructorInfo[] constructors = request.GetConstructors();

        return constructors.Length == 1
            ? constructors[0]
            : throw Refuse(
                $"{request.FullName} has {constructors.Length} public constructors; a generated view builds a command with its one "
                + "public constructor, so give it exactly one.");
    }

    internal static bool Implements(Type request, Type openInterface) =>
        request.GetInterfaces().Any(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == openInterface);

    internal static bool IsCommand(Type request) => Implements(request, typeof(ICommand<>));

    internal static Type? ResponseOf(Type query) => GenericArgumentOf(query, typeof(IQuery<>));

    /// <summary>The <c>TItem</c> of the <c>IListQuery&lt;TItem&gt;</c> <paramref name="query"/> implements, or null.</summary>
    internal static Type? ListItemOf(Type query) => GenericArgumentOf(query, typeof(IListQuery<>));

    private static Type? GenericArgumentOf(Type request, Type openInterface) =>
        request.GetInterfaces()
            .FirstOrDefault(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == openInterface)
            ?.GetGenericArguments()[0];
}
