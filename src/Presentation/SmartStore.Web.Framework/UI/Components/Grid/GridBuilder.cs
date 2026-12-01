using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using SmartStore.Core.Localization;
using SmartStore.Utilities;

namespace SmartStore.Web.Framework.UI
{
    /// <summary>
    /// Builds a <see cref="Grid"/> of <typeparamref name="T"/> rows. The methods keep the names of Telerik's grid builder, so a view ports by replacing
    /// <c>Html.Telerik().Grid&lt;T&gt;()</c> with <c>Html.SmartStore().Grid&lt;T&gt;()</c>.
    /// </summary>
    public class GridBuilder<T, TModel> : ComponentBuilder<Grid, GridBuilder<T, TModel>, TModel> where T : class
    {
        public GridBuilder(Grid component, IHtmlHelper<TModel> htmlHelper)
            : base(component, htmlHelper)
        {
            component.ModelType = typeof(T);
        }

        private IUrlHelper Url => HtmlHelper.ViewContext.GetUrlHelper();

        public GridBuilder<T, TModel> Columns(Action<GridColumnFactory<T>> configure)
        {
            Guard.NotNull(configure, nameof(configure));
            configure(new GridColumnFactory<T>(Component));
            return this;
        }

        public GridBuilder<T, TModel> DataKeys(Action<GridDataKeyFactory<T>> configure)
        {
            Guard.NotNull(configure, nameof(configure));
            configure(new GridDataKeyFactory<T>(Component));
            return this;
        }

        public GridBuilder<T, TModel> DataBinding(Action<GridDataBindingFactory> configure)
        {
            Guard.NotNull(configure, nameof(configure));
            configure(new GridDataBindingFactory(Component, Url));
            return this;
        }

        /// <summary>
        /// Shows <paramref name="data"/>. Without a select URL the grid pages and sorts these rows on the client.
        /// </summary>
        public GridBuilder<T, TModel> BindTo(IEnumerable<T> data)
        {
            Component.Data = data;
            return this;
        }

        public GridBuilder<T, TModel> Total(int total)
        {
            Component.Total = total;
            return this;
        }

        public GridBuilder<T, TModel> Pageable(bool value = true)
        {
            Component.Paging = value;
            return this;
        }

        public GridBuilder<T, TModel> Pageable(Action<GridPagingBuilder> configure)
        {
            Component.Paging = true;
            configure?.Invoke(new GridPagingBuilder(Component));
            return this;
        }

        public GridBuilder<T, TModel> Sortable(bool value = true)
        {
            Component.Sorting = value;
            return this;
        }

        public GridBuilder<T, TModel> Sortable(Action<GridSortingBuilder> configure)
        {
            Component.Sorting = true;
            configure?.Invoke(new GridSortingBuilder(Component));
            return this;
        }

        public GridBuilder<T, TModel> Filterable(bool value = true)
        {
            Component.Filtering = value;
            return this;
        }

        public GridBuilder<T, TModel> Editable(Action<GridEditingBuilder> configure)
        {
            Component.EditMode = GridEditMode.InLine;
            configure?.Invoke(new GridEditingBuilder(Component));
            return this;
        }

        public GridBuilder<T, TModel> ToolBar(Action<GridToolBarFactory> configure)
        {
            Guard.NotNull(configure, nameof(configure));
            configure(new GridToolBarFactory(Component));
            return this;
        }

        public GridBuilder<T, TModel> ClientEvents(Action<GridClientEventsBuilder> configure)
        {
            Guard.NotNull(configure, nameof(configure));
            configure(new GridClientEventsBuilder(Component));
            return this;
        }

        public GridBuilder<T, TModel> PreserveGridState(bool value = true)
        {
            Component.PreserveState = value;
            return this;
        }

        /// <summary>
        /// Kept so views port unchanged: the grid always sends paging, sorting and filtering to the select action.
        /// </summary>
        public GridBuilder<T, TModel> EnableCustomBinding(bool value)
        {
            return this;
        }
    }

    public class GridColumnFactory<T> where T : class
    {
        private readonly Grid _grid;

        public GridColumnFactory(Grid grid)
        {
            _grid = grid;
        }

        public GridColumnBuilder Bound<TValue>(Expression<Func<T, TValue>> expression)
        {
            var column = new GridColumn { Member = GridExpressionHelper.GetMemberPath(expression), MemberType = typeof(TValue) };
            _grid.Columns.Add(column);
            return new GridColumnBuilder(column);
        }

        public GridColumnBuilder Bound(string member)
        {
            Guard.NotEmpty(member, nameof(member));

            var column = new GridColumn { Member = member };
            _grid.Columns.Add(column);
            return new GridColumnBuilder(column);
        }

        /// <summary>
        /// A column without a bound member. Set its content with <see cref="GridColumnBuilder.ClientTemplate(string)"/>.
        /// </summary>
        public GridColumnBuilder Template()
        {
            var column = new GridColumn { Sortable = false, ReadOnly = true };
            _grid.Columns.Add(column);
            return new GridColumnBuilder(column);
        }

        public GridColumnBuilder Command(Action<GridCommandFactory> configure)
        {
            Guard.NotNull(configure, nameof(configure));

            var column = new GridColumn { Sortable = false, ReadOnly = true, Align = "right" };
            configure(new GridCommandFactory(column.Commands));
            _grid.Columns.Add(column);
            return new GridColumnBuilder(column);
        }
    }

    public class GridColumnBuilder : IHideObjectMembers
    {
        public GridColumnBuilder(GridColumn column)
        {
            Column = column;
        }

        public GridColumn Column { get; }

        public GridColumnBuilder Title(string title)
        {
            Column.Title = title;
            return this;
        }

        public GridColumnBuilder Width(string width)
        {
            Column.Width = width;
            return this;
        }

        public GridColumnBuilder Width(int pixels)
        {
            Column.Width = pixels + "px";
            return this;
        }

        public GridColumnBuilder ClientTemplate(string template)
        {
            Column.ClientTemplate = template;
            return this;
        }

        public GridColumnBuilder ClientTemplate(IHtmlContent template)
        {
            Column.ClientTemplate = template?.ToHtmlString();
            return this;
        }

        public GridColumnBuilder Format(string format)
        {
            Column.Format = format;
            return this;
        }

        public GridColumnBuilder Sortable(bool value)
        {
            Column.Sortable = value;
            return this;
        }

        public GridColumnBuilder Filterable(bool value)
        {
            Column.Filterable = value;
            return this;
        }

        public GridColumnBuilder Hidden(bool value = true)
        {
            Column.Visible = !value;
            return this;
        }

        public GridColumnBuilder Visible(bool value)
        {
            Column.Visible = value;
            return this;
        }

        public GridColumnBuilder ReadOnly(bool value = true)
        {
            Column.ReadOnly = value;
            return this;
        }

        public GridColumnBuilder Encoded(bool value)
        {
            Column.Encoded = value;
            return this;
        }

        /// <summary>
        /// The inline editor: <c>input</c>, <c>number</c>, <c>tickCross</c>, or <c>list</c> with <paramref name="values"/> (value to text).
        /// </summary>
        public GridColumnBuilder Editor(string editor, IDictionary<string, string> values = null)
        {
            Column.Editor = editor;
            Column.EditorValues = values;
            return this;
        }

        public GridColumnBuilder Editor(IEnumerable<SelectListItem> items)
        {
            return Editor("list", items.ToDictionarySafe(x => x.Value, x => x.Text));
        }

        public GridColumnBuilder HtmlAttributes(object attributes)
        {
            Column.HtmlAttributes.Merge(CommonHelper.ObjectToDictionary(attributes));
            return this;
        }

        public GridColumnBuilder HeaderHtmlAttributes(object attributes)
        {
            Column.HeaderHtmlAttributes.Merge(CommonHelper.ObjectToDictionary(attributes));
            return this;
        }

        public GridColumnBuilder Centered()
        {
            Column.Align = "center";
            return this;
        }

        public GridColumnBuilder RightAlign()
        {
            Column.Align = "right";
            return this;
        }
    }

    public class GridCommandFactory : IHideObjectMembers
    {
        private readonly IList<GridCommandButton> _commands;

        public GridCommandFactory(IList<GridCommandButton> commands)
        {
            _commands = commands;
        }

        public GridEditCommandBuilder Edit()
        {
            return new GridEditCommandBuilder(Add("edit"));
        }

        public GridCommandButtonBuilder Delete()
        {
            return new GridCommandButtonBuilder(Add("delete"));
        }

        public GridCommandButtonBuilder Custom(string name)
        {
            Guard.NotEmpty(name, nameof(name));
            return new GridCommandButtonBuilder(Add(name));
        }

        private GridCommandButton Add(string name)
        {
            var command = new GridCommandButton { Name = name };
            _commands.Add(command);
            return command;
        }
    }

    public class GridCommandButtonBuilder : IHideObjectMembers
    {
        public GridCommandButtonBuilder(GridCommandButton command)
        {
            Command = command;
        }

        public GridCommandButton Command { get; }

        public GridCommandButtonBuilder Text(string text)
        {
            Command.Text = text;
            return this;
        }

        public GridCommandButtonBuilder HtmlAttributes(object attributes)
        {
            Command.HtmlAttributes.Merge(CommonHelper.ObjectToDictionary(attributes));
            return this;
        }

        /// <summary>
        /// Sets the text of a delete (or insert) button from the shop's resources (formerly in ScaffoldExtensions).
        /// </summary>
        public GridCommandButtonBuilder Localize(Localizer T)
        {
            Command.Text = Command.Name == "insert"
                ? T("Admin.Common.AddNew").Text
                : T("Admin.Common.Delete").Text;
            return this;
        }
    }

    public class GridEditCommandBuilder : IHideObjectMembers
    {
        public GridEditCommandBuilder(GridCommandButton command)
        {
            Command = command;
        }

        public GridCommandButton Command { get; }

        public GridEditCommandBuilder Text(string text)
        {
            Command.Text = text;
            return this;
        }

        public GridEditCommandBuilder UpdateText(string text)
        {
            Command.UpdateText = text;
            return this;
        }

        public GridEditCommandBuilder CancelText(string text)
        {
            Command.CancelText = text;
            return this;
        }

        public GridEditCommandBuilder InsertText(string text)
        {
            Command.InsertText = text;
            return this;
        }

        /// <summary>
        /// Sets the edit, save, cancel and insert texts from the shop's resources (formerly in ScaffoldExtensions).
        /// </summary>
        public GridEditCommandBuilder Localize(Localizer T)
        {
            return Text(T("Admin.Common.Edit").Text)
                .UpdateText(T("Admin.Common.Save").Text)
                .CancelText(T("Admin.Common.Cancel").Text)
                .InsertText(T("Admin.Telerik.GridLocalization.Insert").Text);
        }
    }

    public class GridDataKeyFactory<T> : IHideObjectMembers where T : class
    {
        private readonly Grid _grid;

        public GridDataKeyFactory(Grid grid)
        {
            _grid = grid;
        }

        public GridDataKeyBuilder Add<TValue>(Expression<Func<T, TValue>> expression)
        {
            var key = new GridDataKey { Name = GridExpressionHelper.GetMemberPath(expression) };
            _grid.DataKeys.Add(key);
            return new GridDataKeyBuilder(key);
        }
    }

    public class GridDataKeyBuilder : IHideObjectMembers
    {
        private readonly GridDataKey _key;

        public GridDataKeyBuilder(GridDataKey key)
        {
            _key = key;
        }

        public GridDataKeyBuilder RouteKey(string routeKey)
        {
            _key.RouteKey = routeKey;
            return this;
        }
    }

    public class GridDataBindingFactory : IHideObjectMembers
    {
        private readonly Grid _grid;
        private readonly IUrlHelper _url;

        public GridDataBindingFactory(Grid grid, IUrlHelper url)
        {
            _grid = grid;
            _url = url;
        }

        public GridDataBindingFactory Ajax()
        {
            return this;
        }

        public GridDataBindingFactory Enabled(bool value)
        {
            return this;
        }

        public GridDataBindingFactory Select(string action, string controller, object routeValues = null)
        {
            _grid.SelectUrl = _url.Action(action, controller, routeValues);
            return this;
        }

        public GridDataBindingFactory Update(string action, string controller, object routeValues = null)
        {
            _grid.UpdateUrl = _url.Action(action, controller, routeValues);
            return this;
        }

        public GridDataBindingFactory Insert(string action, string controller, object routeValues = null)
        {
            _grid.InsertUrl = _url.Action(action, controller, routeValues);
            return this;
        }

        public GridDataBindingFactory Delete(string action, string controller, object routeValues = null)
        {
            _grid.DeleteUrl = _url.Action(action, controller, routeValues);
            return this;
        }
    }

    public class GridPagingBuilder : IHideObjectMembers
    {
        private readonly Grid _grid;

        public GridPagingBuilder(Grid grid)
        {
            _grid = grid;
        }

        public GridPagingBuilder PageSize(int pageSize)
        {
            _grid.PageSize = pageSize;
            return this;
        }

        public GridPagingBuilder Position(GridPagerPosition position)
        {
            _grid.PagerPosition = position;
            return this;
        }

        public GridPagingBuilder Enabled(bool value)
        {
            _grid.Paging = value;
            return this;
        }
    }

    public class GridSortingBuilder : IHideObjectMembers
    {
        private readonly Grid _grid;

        public GridSortingBuilder(Grid grid)
        {
            _grid = grid;
        }

        public GridSortingBuilder SortMode(GridSortMode mode)
        {
            _grid.SortMode = mode;
            return this;
        }

        public GridSortingBuilder AllowUnsort(bool value)
        {
            _grid.AllowUnsort = value;
            return this;
        }

        public GridSortingBuilder Enabled(bool value)
        {
            _grid.Sorting = value;
            return this;
        }
    }

    public class GridEditingBuilder : IHideObjectMembers
    {
        private readonly Grid _grid;

        public GridEditingBuilder(Grid grid)
        {
            _grid = grid;
        }

        public GridEditingBuilder Mode(GridEditMode mode)
        {
            _grid.EditMode = mode;
            return this;
        }

        public GridEditingBuilder DisplayDeleteConfirmation(bool value)
        {
            _grid.DisplayDeleteConfirmation = value;
            return this;
        }

        public GridEditingBuilder Enabled(bool value)
        {
            _grid.EditMode = value ? GridEditMode.InLine : null;
            return this;
        }
    }

    public class GridToolBarFactory : IHideObjectMembers
    {
        private readonly Grid _grid;

        public GridToolBarFactory(Grid grid)
        {
            _grid = grid;
        }

        public GridCommandButtonBuilder Insert()
        {
            _grid.InsertCommand = new GridCommandButton { Name = "insert" };
            return new GridCommandButtonBuilder(_grid.InsertCommand);
        }

        public void Template(IHtmlContent content)
        {
            _grid.ToolbarTemplate = content;
        }

        public void Template(string html)
        {
            _grid.ToolbarTemplate = new HtmlString(html);
        }
    }

    public class GridClientEventsBuilder : IHideObjectMembers
    {
        private readonly Grid _grid;

        public GridClientEventsBuilder(Grid grid)
        {
            _grid = grid;
        }

        private GridClientEventsBuilder Set(string name, string handler)
        {
            _grid.ClientEvents[name] = handler;
            return this;
        }

        /// <summary>
        /// Before each load. The handler may set <c>e.data</c> to an object whose members are posted with the request.
        /// </summary>
        public GridClientEventsBuilder OnDataBinding(string handler) => Set("dataBinding", handler);

        public GridClientEventsBuilder OnDataBound(string handler) => Set("dataBound", handler);

        /// <summary>
        /// For each rendered row: <c>e.row</c> (the row element) and <c>e.dataItem</c>.
        /// </summary>
        public GridClientEventsBuilder OnRowDataBound(string handler) => Set("rowDataBound", handler);

        public GridClientEventsBuilder OnEdit(string handler) => Set("edit", handler);

        /// <summary>
        /// Before an inline save: <c>e.values</c> are posted; call <c>e.preventDefault()</c> to cancel.
        /// </summary>
        public GridClientEventsBuilder OnSave(string handler) => Set("save", handler);

        public GridClientEventsBuilder OnDelete(string handler) => Set("delete", handler);

        /// <summary>
        /// A failed request: <c>e.XMLHttpRequest</c>. Call <c>e.preventDefault()</c> to suppress the default message.
        /// </summary>
        public GridClientEventsBuilder OnError(string handler) => Set("error", handler);

        /// <summary>
        /// A custom command button was clicked: <c>e.name</c>, <c>e.dataItem</c>.
        /// </summary>
        public GridClientEventsBuilder OnCommand(string handler) => Set("command", handler);
    }

    internal static class GridExpressionHelper
    {
        public static string GetMemberPath(LambdaExpression expression)
        {
            Guard.NotNull(expression, nameof(expression));

            var names = new List<string>();
            var body = expression.Body;

            if (body is UnaryExpression unary && body.NodeType == ExpressionType.Convert)
            {
                body = unary.Operand;
            }

            while (body is MemberExpression member)
            {
                names.Insert(0, member.Member.Name);
                body = member.Expression;
            }

            if (names.Count == 0 || !(body is ParameterExpression))
            {
                throw new ArgumentException("The expression must be a property path such as x => x.Customer.Email.", nameof(expression));
            }

            return string.Join(".", names);
        }
    }
}
