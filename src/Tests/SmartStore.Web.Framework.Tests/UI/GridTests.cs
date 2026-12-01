using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using JavaScriptEngineSwitcher.V8;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartStore.Core.Localization;
using SmartStore.Services.Helpers;
using SmartStore.Web.Framework.Modelling;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework.Tests.UI
{
    public class GridRow
    {
        public int Id { get; set; }

        public int ProductId { get; set; }

        [Display(Name = "Product name")]
        public string Name { get; set; }

        public decimal Price { get; set; }

        public int? Stock { get; set; }

        public bool Published { get; set; }
    }

    /// <summary>
    /// The data grid's server side: the request binder, the JSON result, ForCommand, and the markup the client script reads.
    /// </summary>
    [TestFixture]
    public class GridTests
    {
        private WebApplication _app;
        private HttpClient _client;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = TestContext.CurrentContext.TestDirectory
            });
            builder.WebHost.UseTestServer();

            builder.Services.AddSingleton(Mock.Of<IDateTimeHelper>());
            builder.Services.AddSingleton<Localizer>((key, args) => new LocalizedString("[" + key + "]"));
            builder.Services.AddTransient<ComponentRenderer<Grid>, GridRenderer>();
            builder.Services.AddTransient<ComponentRenderer<NumericTextBox>, NumericTextBoxRenderer>();
            builder.Services.AddTransient<ComponentRenderer<TreeView>, TreeViewRenderer>();
            builder.Services.AddControllersWithViews().AddApplicationPart(typeof(GridTests).Assembly);

            _app = builder.Build();
            _app.MapControllerRoute("default", "{controller}/{action}");
            await _app.StartAsync();

            _client = _app.GetTestClient();
        }

        [OneTimeTearDown]
        public async Task TearDown()
        {
            _client?.Dispose();
            if (_app != null)
            {
                await _app.DisposeAsync();
            }
        }

        private async Task<string> Send(HttpRequestMessage request)
        {
            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
            return body;
        }

        [Test]
        public async Task Binder_reads_page_size_sort_and_filter_from_the_posted_form()
        {
            // The form Tabulator posts (jQuery's $.param of { page, size, sort: [...], filter: [...] }) plus a search field.
            var form = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("page", "3"),
                new KeyValuePair<string, string>("size", "20"),
                new KeyValuePair<string, string>("sort[0][field]", "Price"),
                new KeyValuePair<string, string>("sort[0][dir]", "desc"),
                new KeyValuePair<string, string>("sort[1][field]", "Name"),
                new KeyValuePair<string, string>("sort[1][dir]", "asc"),
                new KeyValuePair<string, string>("filter[0][field]", "Name"),
                new KeyValuePair<string, string>("filter[0][type]", "like"),
                new KeyValuePair<string, string>("filter[0][value]", "shoe"),
                new KeyValuePair<string, string>("filter[1][field]", "Price"),
                new KeyValuePair<string, string>("filter[1][type]", ">="),
                new KeyValuePair<string, string>("filter[1][value]", "10.5"),
                new KeyValuePair<string, string>("searchName", "boots")
            });

            var json = JObject.Parse(await Send(new HttpRequestMessage(HttpMethod.Post, "/GridTest/Echo") { Content = form }));

            Assert.That((string)json["command"], Is.EqualTo("3|20|Price:Descending,Name:Ascending|Name Contains shoe,Price IsGreaterThanOrEqualTo 10.5"));
            Assert.That((string)json["searchName"], Is.EqualTo("boots"));
        }

        [Test]
        public async Task Binder_defaults_to_page_one_without_paging_and_reads_the_query_string()
        {
            var json = JObject.Parse(await Send(new HttpRequestMessage(HttpMethod.Get, "/GridTest/Echo?sort[0][field]=Name&filter[0][field]=Stock&filter[0][type]=unknown&filter[0][value]=1")));

            // An unknown filter type is dropped; a sort without direction is ascending.
            Assert.That((string)json["command"], Is.EqualTo("1|0|Name:Ascending|"));
        }

        [Test]
        public async Task Result_serializes_to_the_data_and_total_the_client_grid_reads()
        {
            var json = JObject.Parse(await Send(new HttpRequestMessage(HttpMethod.Post, "/GridTest/List")));

            Assert.That((int)json["total"], Is.EqualTo(42));
            Assert.That(json["data"], Has.Count.EqualTo(2));
            // Row members keep their names, as client templates (<#= Name #>) read them.
            Assert.That((string)json["data"][0]["Name"], Is.EqualTo("Red shoe"));
            Assert.That((decimal)json["data"][1]["Price"], Is.EqualTo(9.99m));
            Assert.That(json.ContainsKey("aggregates"), Is.False, "Null aggregates are omitted.");

            var withAggregates = JObject.Parse(await Send(new HttpRequestMessage(HttpMethod.Post, "/GridTest/List?aggregates=true")));
            Assert.That((string)withAggregates["aggregates"]["Sum"], Is.EqualTo("29.98"));
        }

        [Test]
        public void ForCommand_filters_sorts_and_pages()
        {
            var rows = new List<GridRow>
            {
                new GridRow { Id = 1, Name = "Red shoe", Price = 19.99m, Stock = 5 },
                new GridRow { Id = 2, Name = "Blue SHOE", Price = 10.5m, Stock = null },
                new GridRow { Id = 3, Name = "Shoe horn", Price = 3m, Stock = 1 },
                new GridRow { Id = 4, Name = "Green shoe", Price = 25m, Stock = 0 },
                new GridRow { Id = 5, Name = null, Price = 30m }
            };

            var command = GridCommand.Parse(2, 2, "Price-asc", "Name~like~shoe~and~Price~>=~10.5");
            var filtered = rows.ForCommand(command).ToList();

            // Contains is case-sensitive ("Blue SHOE" and "Shoe horn" do not contain "shoe"); null names do not match.
            Assert.That(filtered.Select(x => x.Id), Is.EqualTo(new[] { 1, 4 }));
            Assert.That(filtered.PagedForCommand(command), Is.Empty);
            Assert.That(rows.ForCommand(GridCommand.Parse(2, 2, "Price-desc", null)).PagedForCommand(GridCommand.Parse(2, 2, null, null)).Select(x => x.Id),
                Is.EqualTo(new[] { 1, 2 }));

            // A nullable member compares with its value; a value the column cannot hold matches no row.
            Assert.That(rows.ForCommand(GridCommand.Parse(1, 0, "Id-asc", "Stock~<~2")).Select(x => x.Id), Is.EqualTo(new[] { 3, 4 }));
            Assert.That(rows.ForCommand(GridCommand.Parse(1, 0, null, "Price~=~abc")), Is.Empty);

            Assert.That(command.FilterDescriptors.GetValueFromAppliedFilters("price"), Is.EqualTo("10.5"));
            Assert.That(command.FilterDescriptors.GetValueFromAppliedFilters("Price", GridFilterOperator.IsEqualTo), Is.Empty);
        }

        [Test]
        public void Saved_state_parses_back_to_the_same_command()
        {
            var command = new GridCommand { Page = 4, PageSize = 50 };
            command.SortDescriptors.Add(new SortDescriptor { Member = "Customer.Email", SortDirection = ListSortDirection.Descending });
            command.FilterDescriptors.Add(new GridFilter { Member = "Name", Operator = GridFilterOperator.StartsWith, Value = "a~b" });

            var parsed = GridCommand.Parse(command.Page, command.PageSize, command.FormatOrderBy(), command.FormatFilter());

            Assert.That(parsed.Page, Is.EqualTo(4));
            Assert.That(parsed.PageSize, Is.EqualTo(50));
            Assert.That(parsed.SortDescriptors.Single().Member, Is.EqualTo("Customer.Email"));
            Assert.That(parsed.SortDescriptors.Single().SortDirection, Is.EqualTo(ListSortDirection.Descending));
            Assert.That(parsed.FilterDescriptors.Single().Operator, Is.EqualTo(GridFilterOperator.StartsWith));
            Assert.That(parsed.FilterDescriptors.Single().Value, Is.EqualTo("a~b"));
        }

        [Test]
        public async Task Grid_renders_the_options_the_client_script_reads()
        {
            var html = await Send(new HttpRequestMessage(HttpMethod.Get, "/GridTest/Render"));

            var match = Regex.Match(html, "^<div id=\"rates-grid\" class=\"sm-grid\" data-sm-grid=\"(?<json>[^\"]+)\"><div class=\"sm-grid-table\"></div></div>$");
            Assert.That(match.Success, html);

            var options = JObject.Parse(WebUtility.HtmlDecode(match.Groups["json"].Value));

            Assert.That(options["dataKeys"].ToString(Newtonsoft.Json.Formatting.None), Is.EqualTo("[{\"field\":\"Id\",\"routeKey\":\"id\"}]"));
            Assert.That((string)options["urls"]["select"], Is.EqualTo("/GridTest/List?storeId=3"));
            Assert.That((string)options["urls"]["update"], Is.EqualTo("/GridTest/Update"));
            Assert.That((string)options["urls"]["delete"], Is.EqualTo("/GridTest/Delete"));
            Assert.That((int)options["pageSize"], Is.EqualTo(15));
            Assert.That((bool)options["editable"], Is.True);
            Assert.That((string)options["events"]["dataBinding"], Is.EqualTo("onRatesBinding"));
            Assert.That((string)options["texts"]["noRecords"], Is.EqualTo("[Admin.Telerik.GridLocalization.NoRecords]"));

            var columns = (JArray)options["columns"];
            Assert.That(columns, Has.Count.EqualTo(4));

            // Title from the display name, read-only, sortable.
            Assert.That((string)columns[0]["field"], Is.EqualTo("Name"));
            Assert.That((string)columns[0]["title"], Is.EqualTo("Product name"));
            Assert.That((bool)columns[0]["editable"], Is.False);
            Assert.That((bool)columns[0]["sortable"], Is.True);

            // "{0:0.00}" becomes two decimals; RightAlign; editable with a number editor.
            Assert.That((int)columns[1]["decimals"], Is.EqualTo(2));
            Assert.That((string)columns[1]["align"], Is.EqualTo("right"));
            Assert.That((bool)columns[1]["editable"], Is.True);
            Assert.That((string)columns[1]["editor"], Is.EqualTo("number"));
            Assert.That((string)columns[1]["dataType"], Is.EqualTo("number"));

            Assert.That((string)columns[2]["template"], Is.EqualTo("<# if (Published) { #>yes<# } #>"));
            Assert.That((string)columns[2]["align"], Is.EqualTo("center"));

            // Localize(T) sets the texts of the edit and delete commands.
            var commands = (JArray)columns[3]["commands"];
            Assert.That((string)commands[0]["name"], Is.EqualTo("edit"));
            Assert.That((string)commands[0]["text"], Is.EqualTo("[Admin.Common.Edit]"));
            Assert.That((string)commands[0]["updateText"], Is.EqualTo("[Admin.Common.Save]"));
            Assert.That((string)commands[1]["text"], Is.EqualTo("[Admin.Common.Delete]"));
            Assert.That((string)commands[2]["name"], Is.EqualTo("edit-rate"));
        }

        // Telerik posted every data key under its route key; a grid that kept only the last one lost the row's Id.
        [Test]
        public async Task Update_and_delete_post_every_data_key_under_its_route_key()
        {
            var html = await Send(new HttpRequestMessage(HttpMethod.Get, "/GridTest/TwoKeys"));
            var options = WebUtility.HtmlDecode(Regex.Match(html, "data-sm-grid=\"(?<json>[^\"]+)\"").Groups["json"].Value);

            var posts = RunGrid(options, new JObject { ["Id"] = 5, ["ProductId"] = 9, ["Name"] = "Red shoe", ["Price"] = 3.5m }, @"
                var row = { getData: function () { return item; }, getElement: function () { return null; } };
                grid.editing = { row: row, isNew: false, draft: { Name: 'Blue shoe' } };
                grid.save();
                grid.remove(row);");

            Assert.That(posts, Has.Count.EqualTo(2));

            // The grid has an Edit command but no Editable(), so Name is edited inline and posted, as with Telerik.
            Assert.That((string)posts[0]["url"], Is.EqualTo("/GridTest/Update"));
            Assert.That(posts[0]["values"].ToString(Newtonsoft.Json.Formatting.None), Is.EqualTo(
                "{\"Name\":\"Blue shoe\",\"Id\":5,\"ProductId\":9,\"productId\":9}"));

            Assert.That((string)posts[1]["url"], Is.EqualTo("/GridTest/Delete"));
            Assert.That(posts[1]["values"].ToString(Newtonsoft.Json.Formatting.None), Is.EqualTo("{\"Id\":5,\"productId\":9}"));
        }

        /// <summary>
        /// Runs <paramref name="script"/> against a SmartGrid from smartstore.grid.js with the rendered <paramref name="options"/>
        /// and the row <c>item</c>, without Tabulator or a page, and returns what the grid posted.
        /// </summary>
        private static JArray RunGrid(string options, JObject item, string script)
        {
            using var engine = new V8JsEngine();

            // Only what the script needs to load and to post: jQuery's each, and a confirm that accepts deletes.
            engine.Execute(@"
                var jQuery = function () { };
                jQuery.fn = {};
                jQuery.each = function (items, fn) { for (var i = 0; i < items.length; i++) fn.call(items[i], i, items[i]); };
                var document = {};
                var confirm = function () { return true; };");
            engine.Execute(File.ReadAllText(Path.Combine(WebRoot(), "Scripts", "smartstore.grid.js")));

            engine.SetVariableValue("options", options);
            engine.SetVariableValue("itemJson", item.ToString());
            engine.Execute(@"
                var posts = [];
                var item = JSON.parse(itemJson);
                var grid = Object.create(SmartGrid.prototype);
                grid.options = JSON.parse(options);
                grid.texts = grid.options.texts;
                grid.raise = function (name, props) { props.isDefaultPrevented = false; return props; };
                grid._post = function (url, values) { posts.push({ url: url, values: values }); return { then: function () { } }; };");
            engine.Execute(script);

            return JArray.Parse(engine.Evaluate<string>("JSON.stringify(posts)"));
        }

        private static string WebRoot()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Presentation", "SmartStore.Web", "Scripts")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "src/Presentation/SmartStore.Web above the test directory");

            return Path.Combine(dir.FullName, "src", "Presentation", "SmartStore.Web");
        }

        // Shop data in a client template: <#: #> writes it as text, <#= #> writes it as markup (for ids and markup the server built).
        [Test]
        public void Client_template_encodes_values_written_with_the_escape_tag()
        {
            var html = RenderClientTemplate(
                "<a href=\"/Admin/Category/Edit/<#= CategoryId #>\"><#: Category #></a><#= Badge #>",
                new JObject
                {
                    ["CategoryId"] = 7,
                    ["Category"] = "<b>x</b><script>alert(1)</script>",
                    ["Badge"] = "<span class='badge'>new</span>"
                });

            Assert.That(html, Is.EqualTo(
                "<a href=\"/Admin/Category/Edit/7\">&lt;b&gt;x&lt;/b&gt;&lt;script&gt;alert(1)&lt;/script&gt;</a><span class='badge'>new</span>"));
        }

        /// <summary>
        /// Renders a grid client template as smartstore.grid.js does: underscore's template with the grid's own template settings.
        /// </summary>
        // Loads underscore.js only, not Scripts/underscore.mixins.js, whose _.escape replacement (bug #251) stops <#: #> from
        // encoding on the page. Load the mixins here too once #251 has fixed it.
        private static string RenderClientTemplate(string template, JObject dataItem)
        {
            var webRoot = WebRoot();
            var gridScript = File.ReadAllText(Path.Combine(webRoot, "Scripts", "smartstore.grid.js"));
            var settings = Regex.Match(gridScript, @"var templateSettings = (\{[\s\S]+?\});").Groups[1].Value;
            Assert.That(settings, Is.Not.Empty, "templateSettings in smartstore.grid.js");

            using var engine = new V8JsEngine();
            engine.Execute(File.ReadAllText(Path.Combine(webRoot, "Content", "vendors", "underscore", "underscore.js")));
            engine.SetVariableValue("template", template);
            engine.SetVariableValue("item", dataItem.ToString());

            return engine.Evaluate<string>("_.template(template, " + settings + ")(JSON.parse(item))");
        }

        [Test]
        public async Task NumericTextBox_renders_an_invariant_number_input()
        {
            var html = await Send(new HttpRequestMessage(HttpMethod.Get, "/GridTest/Numeric"));

            Assert.That(html, Is.EqualTo(
                "<input id=\"Price\" class=\"form-control numerictextbox\" type=\"number\" name=\"Price\" value=\"1234.5000\" min=\"0.0000\" step=\"any\" placeholder=\"Enter\" />" +
                "<input type=\"hidden\" name=\"__Invariant\" value=\"Price\" />" +
                "<input id=\"Qty\" class=\"form-control numerictextbox\" type=\"number\" name=\"Qty\" value=\"3\" max=\"10\" step=\"2\" />" +
                "<input type=\"hidden\" name=\"__Invariant\" value=\"Qty\" />"));
        }

        [Test]
        public async Task TreeView_renders_nested_items_and_its_options()
        {
            var html = await Send(new HttpRequestMessage(HttpMethod.Get, "/GridTest/Tree"));

            Assert.That(html, Is.EqualTo(
                "<div id=\"token-tree\" class=\"sm-treeview sm-treeview-lines\" data-sm-treeview=\"{&quot;url&quot;:&quot;/GridTest/Children&quot;,&quot;dragAndDrop&quot;:true,&quot;events&quot;:{&quot;select&quot;:&quot;onSelect&quot;}}\">" +
                "<ul class=\"sm-treeview-group\">" +
                "<li isleaf=\"false\" class=\"sm-treeview-item collapsed\" data-value=\"Order\"><div class=\"sm-treeview-node\"><span class=\"sm-treeview-toggle\"></span><span class=\"sm-treeview-text\">Order &amp; Co</span></div>" +
                "<ul class=\"sm-treeview-group\">" +
                "<li isleaf=\"true\" class=\"sm-treeview-item\" data-value=\"Order.Id\"><div class=\"sm-treeview-node\"><span class=\"sm-treeview-toggle invisible\"></span><span class=\"sm-treeview-text\">Id</span></div></li>" +
                "</ul></li>" +
                "</ul></div>"));
        }
    }

    public class GridTestController : Controller
    {
        private IHtmlHelper<object> CreateHtmlHelper()
        {
            var html = HttpContext.RequestServices.GetRequiredService<IHtmlHelper<object>>();
            var viewContext = new ViewContext(ControllerContext, new NullView(), new ViewDataDictionary<object>(ViewData), TempData, TextWriter.Null, new HtmlHelperOptions());
            ((IViewContextAware)html).Contextualize(viewContext);
            return html;
        }

        public IActionResult Echo(GridCommand command, string searchName)
        {
            var text = string.Join("|",
                command.Page,
                command.PageSize,
                string.Join(",", command.SortDescriptors.Select(x => x.Member + ":" + x.SortDirection)),
                string.Join(",", command.FilterDescriptors.Select(x => x.Member + " " + x.Operator + " " + x.Value)));

            return Json(new { command = text, searchName });
        }

        // The production path: SmartController's JsonNet filter turns Json(model) into a JsonNetResult.
        public IActionResult List(bool aggregates = false)
        {
            var model = new GridModel<GridRow>(new[]
            {
                new GridRow { Id = 1, Name = "Red shoe", Price = 19.99m },
                new GridRow { Id = 2, Name = "Blue shoe", Price = 9.99m }
            }, 42);

            if (aggregates)
            {
                model.Aggregates = new { Sum = "29.98" };
            }

            return new JsonNetResult(HttpContext.RequestServices.GetRequiredService<IDateTimeHelper>()) { Data = model };
        }

        public IActionResult Render()
        {
            var html = CreateHtmlHelper();
            Localizer T = HttpContext.RequestServices.GetRequiredService<Localizer>();

            var markup = html.SmartStore().Grid<GridRow>()
                .Name("rates-grid")
                .DataKeys(keys => keys.Add(x => x.Id).RouteKey("id"))
                .Columns(columns =>
                {
                    columns.Bound(x => x.Name).ReadOnly();
                    columns.Bound(x => x.Price).Format("{0:0.00}").RightAlign();
                    columns.Bound(x => x.Published).ClientTemplate("<# if (Published) { #>yes<# } #>").Centered().ReadOnly();
                    columns.Command(commands =>
                    {
                        commands.Edit().Localize(T);
                        commands.Delete().Localize(T);
                        commands.Custom("edit-rate").Text("Edit rate");
                    });
                })
                .DataBinding(binding => binding.Ajax()
                    .Select("List", "GridTest", new { storeId = 3 })
                    .Update("Update", "GridTest")
                    .Delete("Delete", "GridTest"))
                .Pageable(pager => pager.PageSize(15))
                .Editable(edit => edit.Mode(GridEditMode.InLine))
                .ClientEvents(events => events.OnDataBinding("onRatesBinding"))
                .EnableCustomBinding(true)
                .ToHtmlString();

            return Content(markup);
        }

        // Two keys, as admin's option and value grids declare them: the row's Id, and its parent's id under the action's parameter name.
        public IActionResult TwoKeys()
        {
            var markup = CreateHtmlHelper().SmartStore().Grid<GridRow>()
                .Name("values-grid")
                .DataKeys(keys =>
                {
                    keys.Add(x => x.Id);
                    keys.Add(x => x.ProductId).RouteKey("productId");
                })
                .Columns(columns =>
                {
                    columns.Bound(x => x.Name);
                    columns.Bound(x => x.Price).ReadOnly();
                    columns.Command(commands =>
                    {
                        commands.Edit();
                        commands.Delete();
                    });
                })
                .DataBinding(binding => binding.Ajax()
                    .Update("Update", "GridTest")
                    .Delete("Delete", "GridTest"))
                .ToHtmlString();

            return Content(markup);
        }

        public IActionResult Numeric()
        {
            var html = CreateHtmlHelper();

            var markup =
                html.SmartStore().NumericTextBox<decimal>().Name("Price").Value(1234.5m).MinValue(0m).DecimalDigits(4).EmptyMessage("Enter").ToHtmlString() +
                html.SmartStore().IntegerTextBox().Name("Qty").Value(3).MaxValue(10).IncrementStep(2).ToHtmlString();

            return Content(markup);
        }

        public IActionResult Tree()
        {
            var markup = CreateHtmlHelper().SmartStore().TreeView()
                .Name("token-tree")
                .DataBinding("Children", "GridTest")
                .ShowLines(true)
                .DragAndDrop(true)
                .OnSelect("onSelect")
                .Items(tv => tv.Add().Text("Order & Co").Value("Order").HtmlAttributes(new { isleaf = "false" })
                    .Items(child => child.Add().Text("Id").Value("Order.Id").HtmlAttributes(new { isleaf = "true" })))
                .ToHtmlString();

            return Content(markup);
        }

        private class NullView : IView
        {
            public string Path => string.Empty;

            public Task RenderAsync(ViewContext context) => Task.CompletedTask;
        }
    }
}
