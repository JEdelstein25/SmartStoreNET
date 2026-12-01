using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using SmartStore.ComponentModel;
using SmartStore.Core.Localization;
using SmartStore.Web.Framework;

namespace SmartStore.Web.Framework.UI
{
    /// <summary>
    /// Writes the grid as <c>&lt;div class="sm-grid" data-sm-grid="{options}"&gt;</c>; <c>smartstore.grid.js</c> turns it into a Tabulator table.
    /// </summary>
    public class GridRenderer : ComponentRenderer<Grid>
    {
        private static readonly Regex _decimalsFormat = new Regex(@"^\{0:(?:0\.(?<zeros>0+)|[NnFf](?<digits>\d+))\}$", RegexOptions.Compiled);
        private static readonly Regex _textAlignStyle = new Regex(@"text-align\s*:\s*(?<align>left|center|right)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly JsonSerializerSettings _jsonSettings = new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            NullValueHandling = NullValueHandling.Ignore,
            ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
            DateTimeZoneHandling = DateTimeZoneHandling.RoundtripKind
        };

        // Row data keeps the model's property names, as the client templates and the select action's JSON use them.
        private static readonly JsonSerializerSettings _dataSettings = new JsonSerializerSettings
        {
            ContractResolver = SmartContractResolver.Instance,
            ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
            DateTimeZoneHandling = DateTimeZoneHandling.RoundtripKind
        };

        protected override void WriteHtmlCore(HtmlTextWriter writer)
        {
            var grid = Component;

            grid.HtmlAttributes.AppendCssClass("sm-grid");
            if (grid.PreserveState)
            {
                grid.HtmlAttributes.AppendCssClass("grid-preservestate");
            }

            writer.AddAttributes(grid.HtmlAttributes);
            writer.AddAttribute("data-sm-grid", JsonConvert.SerializeObject(CreateOptions(grid), _jsonSettings));
            writer.RenderBeginTag("div");

            if (grid.ToolbarTemplate != null)
            {
                writer.AddAttribute("class", "sm-grid-toolbar");
                writer.RenderBeginTag("div");
                writer.Write(grid.ToolbarTemplate.ToHtmlString());
                writer.RenderEndTag();
            }

            writer.AddAttribute("class", "sm-grid-table");
            writer.RenderBeginTag("div");
            writer.RenderEndTag();

            writer.RenderEndTag();
        }

        protected virtual object CreateOptions(Grid grid)
        {
            var T = ViewContext.HttpContext.RequestServices.GetService<Localizer>() ?? ((key, args) => new LocalizedString(key));
            string Text(string key) => T("Admin.Telerik.GridLocalization." + key).Text;

            var editable = grid.IsEditable;
            var options = new Dictionary<string, object>
            {
                ["dataKeys"] = grid.DataKeys.Select(x => new { field = x.Name, routeKey = x.RouteKey ?? x.Name }).ToList(),
                ["urls"] = new { select = grid.SelectUrl, update = grid.UpdateUrl, insert = grid.InsertUrl, delete = grid.DeleteUrl },
                ["paging"] = grid.Paging,
                ["pageSize"] = grid.PageSize,
                ["pagerPosition"] = grid.PagerPosition.ToString().ToLowerInvariant(),
                ["sorting"] = grid.Sorting,
                ["multiSort"] = grid.SortMode == GridSortMode.MultipleColumn,
                ["allowUnsort"] = grid.AllowUnsort,
                ["editable"] = editable,
                ["confirmDelete"] = grid.DisplayDeleteConfirmation,
                ["insert"] = grid.InsertCommand == null ? null : new
                {
                    text = grid.InsertCommand.Text ?? Text("AddNew"),
                    attrs = grid.InsertCommand.HtmlAttributes
                },
                ["events"] = grid.ClientEvents,
                ["columns"] = grid.Columns.Select(x => CreateColumn(grid, x)).ToList(),
                ["texts"] = new
                {
                    noRecords = Text("NoRecords"),
                    displayingItems = Text("DisplayingItems"),
                    page = Text("Page"),
                    pageOf = Text("PageOf"),
                    edit = Text("Edit"),
                    update = Text("Update"),
                    cancel = Text("Cancel"),
                    delete = Text("Delete"),
                    insert = Text("Insert"),
                    deleteConfirmation = Text("DeleteConfirmation"),
                    refresh = Text("Refresh")
                }
            };

            if (grid.Data != null)
            {
                var data = grid.Data.Cast<object>().ToList();
                options["data"] = Newtonsoft.Json.Linq.JToken.FromObject(data, JsonSerializer.Create(_dataSettings));
                options["total"] = grid.Total ?? data.Count;
            }

            if (grid.PreserveState)
            {
                AddState(grid, options);
            }

            return options;
        }

        protected virtual object CreateColumn(Grid grid, GridColumn column)
        {
            var cssClass = column.HtmlAttributes.TryGetValue("class", out var cls) ? cls as string : null;
            var align = column.Align ?? GetAlign(column.HtmlAttributes);
            var headerAlign = GetAlign(column.HeaderHtmlAttributes) ?? align;

            int? decimals = null;
            if (column.Format.HasValue())
            {
                var match = _decimalsFormat.Match(column.Format);
                if (match.Success)
                {
                    decimals = match.Groups["zeros"].Success ? match.Groups["zeros"].Length : int.Parse(match.Groups["digits"].Value);
                }
            }

            return new
            {
                field = column.Member,
                title = column.Title ?? GetDisplayName(column.Member),
                width = column.Width,
                align,
                headerAlign,
                cssClass,
                sortable = column.Member != null && column.Sortable && grid.Sorting,
                filterable = column.Member != null && (column.Filterable ?? grid.Filtering),
                visible = column.Visible,
                template = column.ClientTemplate,
                encoded = column.Encoded,
                decimals,
                dataType = GetDataType(column.MemberType),
                editable = grid.IsEditable && column.Member != null && !column.ReadOnly && !column.IsCommandColumn,
                editor = column.Editor ?? GetEditor(column.MemberType),
                editorValues = column.EditorValues,
                commands = column.IsCommandColumn
                    ? column.Commands.Select(x => new
                    {
                        name = x.Name,
                        text = x.Text,
                        updateText = x.UpdateText,
                        cancelText = x.CancelText,
                        insertText = x.InsertText,
                        attrs = x.HtmlAttributes.Count > 0 ? x.HtmlAttributes : null
                    }).ToList()
                    : null
            };
        }

        private void AddState(Grid grid, IDictionary<string, object> options)
        {
            var key = "GridState." + grid.Id + "__" + ViewContext.RouteData.GenerateRouteIdentifier();
            options["state"] = new
            {
                key,
                href = Url.Action("SetGridState", "Common", new { area = "admin" })
            };

            // Restore the state of a previous request.
            var info = GridStateInfo.Load(ViewContext.TempData, key);
            if (info?.State == null)
                return;

            var command = GridCommand.Parse(info.State.Page, info.State.Size, info.State.OrderBy, info.State.Filter);
            var request = ViewContext.HttpContext.Request;
            var path = request.Path + request.QueryString;

            if (grid.Paging && info.Path.IsCaseInsensitiveEqual(path))
            {
                if (command.PageSize > 0)
                    options["pageSize"] = command.PageSize;

                options["page"] = command.Page;
            }

            if (grid.Sorting && command.SortDescriptors.Count > 0)
            {
                options["initialSort"] = command.SortDescriptors
                    .Select(x => new { column = x.Member, dir = x.SortDirection == ListSortDirection.Descending ? "desc" : "asc" })
                    .ToList();
            }

            if (command.FilterDescriptors.Count > 0)
            {
                options["initialFilter"] = command.FilterDescriptors
                    .Select(x => new { field = x.Member, type = GridFilter.FormatOperator(x.Operator), value = x.Value })
                    .ToList();
            }
        }

        private string GetDisplayName(string member)
        {
            if (member.IsEmpty())
                return null;

            var modelType = Component.ModelType;
            var provider = ViewContext.HttpContext.RequestServices.GetService<IModelMetadataProvider>();

            if (modelType != null && provider != null)
            {
                ModelMetadata metadata = null;
                var containerType = modelType;

                foreach (var name in member.Split('.'))
                {
                    metadata = provider.GetMetadataForProperties(containerType).FirstOrDefault(x => x.PropertyName == name);
                    if (metadata == null)
                        break;

                    containerType = metadata.ModelType;
                }

                if (metadata != null)
                {
                    return metadata.GetDisplayName();
                }
            }

            return member;
        }

        private static string GetAlign(IDictionary<string, object> attributes)
        {
            if (attributes.TryGetValue("align", out var align) && align is string str && str.HasValue())
            {
                return str.ToLowerInvariant();
            }

            if (attributes.TryGetValue("style", out var style) && style is string css)
            {
                var match = _textAlignStyle.Match(css);
                if (match.Success)
                    return match.Groups["align"].Value.ToLowerInvariant();
            }

            return null;
        }

        private static string GetDataType(Type type)
        {
            if (type == null)
                return null;

            type = Nullable.GetUnderlyingType(type) ?? type;

            if (type == typeof(bool))
                return "boolean";
            if (type == typeof(DateTime) || type == typeof(DateTimeOffset))
                return "date";
            if (type.IsNumericType())
                return "number";

            return "string";
        }

        private static string GetEditor(Type type)
        {
            switch (GetDataType(type))
            {
                case "boolean": return "tickCross";
                case "number": return "number";
                default: return "input";
            }
        }
    }
}
