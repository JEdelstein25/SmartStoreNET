using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Routing;

namespace SmartStore.Web.Framework.UI
{
    public enum GridEditMode
    {
        InLine
    }

    public enum GridPagerPosition
    {
        Top,
        Bottom,
        Both
    }

    public enum GridSortMode
    {
        SingleColumn,
        MultipleColumn
    }

    /// <summary>
    /// A data grid that renders on the client with Tabulator (MIT, https://tabulator.info) through <c>smartstore.grid.js</c>.
    /// It loads its rows from <see cref="SelectUrl"/> (the action receives a <see cref="GridCommand"/> and returns a
    /// <see cref="GridModel"/>), or shows <see cref="Data"/> when it has no select URL.
    /// Build it with <c>Html.SmartStore().Grid&lt;T&gt;()</c>, which returns a <see cref="GridBuilder{T, TModel}"/>.
    /// </summary>
    public class Grid : Component
    {
        public Grid()
        {
            Columns = new List<GridColumn>();
            ClientEvents = new Dictionary<string, string>();
            Paging = true;
            PageSize = 25;
            PagerPosition = GridPagerPosition.Bottom;
            Sorting = true;
            DisplayDeleteConfirmation = true;
        }

        public override bool NameIsRequired => true;

        /// <summary>
        /// The row type, used for column titles from its display names.
        /// </summary>
        public System.Type ModelType { get; set; }

        public IList<GridColumn> Columns { get; private set; }

        /// <summary>
        /// The row properties that identify a row (<c>DataKeys(keys => { keys.Add(x => x.Id); keys.Add(x => x.ParentId).RouteKey("parentId"); })</c>).
        /// Update and delete post every key; the first one also identifies the row on the client.
        /// </summary>
        public IList<GridDataKey> DataKeys { get; private set; } = new List<GridDataKey>();

        public string SelectUrl { get; set; }
        public string UpdateUrl { get; set; }
        public string InsertUrl { get; set; }
        public string DeleteUrl { get; set; }

        public bool Paging { get; set; }
        public int PageSize { get; set; }
        public GridPagerPosition PagerPosition { get; set; }

        public bool Sorting { get; set; }
        public GridSortMode SortMode { get; set; }
        public bool AllowUnsort { get; set; }

        public bool Filtering { get; set; }

        public GridEditMode? EditMode { get; set; }

        /// <summary>
        /// Whether rows edit inline: set by <c>Editable()</c>, or, as in Telerik, by an Edit command.
        /// </summary>
        public bool IsEditable => EditMode.HasValue || Columns.Any(x => x.Commands.Any(c => c.Name == "edit"));

        public bool DisplayDeleteConfirmation { get; set; }

        /// <summary>
        /// Adds an "Insert" button to the toolbar that opens a new row for inline editing.
        /// </summary>
        public GridCommandButton InsertCommand { get; set; }

        /// <summary>
        /// Custom toolbar content.
        /// </summary>
        public IHtmlContent ToolbarTemplate { get; set; }

        /// <summary>
        /// Client event name (<c>dataBinding</c>, <c>dataBound</c>, <c>rowDataBound</c>, <c>edit</c>, <c>save</c>, <c>delete</c>, <c>error</c>, <c>command</c>)
        /// to the name of a global JavaScript function.
        /// </summary>
        public IDictionary<string, string> ClientEvents { get; private set; }

        /// <summary>
        /// Rows rendered with the page (Telerik's <c>Grid(Model.Data)</c> or <c>BindTo</c>).
        /// </summary>
        public IEnumerable Data { get; set; }

        /// <summary>
        /// The total row count of <see cref="Data"/> when it is one page of a larger set.
        /// </summary>
        public int? Total { get; set; }

        /// <summary>
        /// Saves page, size, sort and filter after each load and restores them on the next visit (see <see cref="GridStateInfo"/>).
        /// </summary>
        public bool PreserveState { get; set; }
    }

    public class GridDataKey
    {
        /// <summary>
        /// The row property, such as <c>Id</c>.
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// The parameter name the key is posted as to the update and delete actions. Defaults to <see cref="Name"/>.
        /// </summary>
        public string RouteKey { get; set; }
    }

    public class GridColumn
    {
        public GridColumn()
        {
            Sortable = true;
            Visible = true;
            Encoded = true;
            HtmlAttributes = new RouteValueDictionary();
            HeaderHtmlAttributes = new RouteValueDictionary();
            Commands = new List<GridCommandButton>();
        }

        /// <summary>
        /// The bound property (path), or <c>null</c> for template and command columns.
        /// </summary>
        public string Member { get; set; }

        /// <summary>
        /// The member's CLR type, used to pick the inline editor and filter.
        /// </summary>
        public System.Type MemberType { get; set; }

        public string Title { get; set; }

        /// <summary>
        /// A CSS width (<c>"30%"</c>, <c>"120px"</c>).
        /// </summary>
        public string Width { get; set; }

        /// <summary>
        /// Telerik's client template syntax: <c>&lt;#= Field #&gt;</c> writes a field (not encoded), <c>&lt;# code #&gt;</c> runs JavaScript.
        /// </summary>
        public string ClientTemplate { get; set; }

        /// <summary>
        /// A .NET format string such as <c>{0:0.00}</c>. The client applies the number of decimals; format other values on the server.
        /// </summary>
        public string Format { get; set; }

        public bool Sortable { get; set; }
        public bool? Filterable { get; set; }
        public bool Visible { get; set; }
        public bool ReadOnly { get; set; }
        public bool Encoded { get; set; }

        /// <summary>
        /// The inline editor: <c>input</c>, <c>number</c>, <c>tickCross</c> or <c>list</c>. Chosen from the member type when <c>null</c>.
        /// </summary>
        public string Editor { get; set; }

        /// <summary>
        /// The options of a <c>list</c> editor, value to text.
        /// </summary>
        public IDictionary<string, string> EditorValues { get; set; }

        /// <summary>
        /// <c>left</c>, <c>center</c> or <c>right</c>.
        /// </summary>
        public string Align { get; set; }

        public IDictionary<string, object> HtmlAttributes { get; private set; }
        public IDictionary<string, object> HeaderHtmlAttributes { get; private set; }

        public IList<GridCommandButton> Commands { get; private set; }

        public bool IsCommandColumn => Commands.Count > 0;
    }

    /// <summary>
    /// A row or toolbar command: <c>edit</c>, <c>delete</c>, <c>insert</c>, or a custom name.
    /// A custom command's button has the CSS class <c>grid-cmd-{name}</c> and raises the grid's <c>command</c> event.
    /// </summary>
    public class GridCommandButton
    {
        public string Name { get; set; }
        public string Text { get; set; }
        public string UpdateText { get; set; }
        public string CancelText { get; set; }
        public string InsertText { get; set; }
        public IDictionary<string, object> HtmlAttributes { get; } = new RouteValueDictionary();
    }

}
