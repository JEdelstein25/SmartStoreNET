using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Routing;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using SmartStore.Utilities;

namespace SmartStore.Web.Framework.UI
{
    /// <summary>
    /// A tree of nodes that replaces Telerik's TreeView. <c>smartstore.treeview.js</c> expands and collapses nodes, loads
    /// children on demand from <see cref="SelectUrl"/> (posting the node's <c>Value</c> and <c>Text</c>; the action returns
    /// a list of <see cref="TreeViewItem"/>), selects nodes and moves them by drag and drop.
    /// </summary>
    public class TreeView : Component
    {
        public TreeView()
        {
            Items = new List<TreeViewItem>();
            ClientEvents = new Dictionary<string, string>();
        }

        public override bool NameIsRequired => true;

        public IList<TreeViewItem> Items { get; private set; }

        public string SelectUrl { get; set; }

        public bool ShowLines { get; set; }

        public bool DragAndDrop { get; set; }

        /// <summary>
        /// Client event name (<c>dataBinding</c>, <c>select</c>, <c>nodeDropped</c>) to the name of a global JavaScript function.
        /// </summary>
        public IDictionary<string, string> ClientEvents { get; private set; }
    }

    /// <summary>
    /// A tree node. Also the JSON shape a <see cref="TreeView.SelectUrl"/> action returns for the children it loads.
    /// </summary>
    public class TreeViewItem
    {
        public TreeViewItem()
        {
            Enabled = true;
            Encoded = true;
            Items = new List<TreeViewItem>();
            HtmlAttributes = new RouteValueDictionary();
        }

        public string Text { get; set; }
        public string Value { get; set; }
        public bool Encoded { get; set; }
        public bool Enabled { get; set; }
        public bool Expanded { get; set; }

        /// <summary>
        /// The node has children that are loaded when it is expanded.
        /// </summary>
        public bool LoadOnDemand { get; set; }

        public string ImageUrl { get; set; }
        public string Url { get; set; }
        public IDictionary<string, object> HtmlAttributes { get; private set; }
        public IList<TreeViewItem> Items { get; private set; }
    }

    public class TreeViewItemFactory : IHideObjectMembers
    {
        private readonly IList<TreeViewItem> _items;

        public TreeViewItemFactory(IList<TreeViewItem> items)
        {
            _items = items;
        }

        public TreeViewItemBuilder Add()
        {
            var item = new TreeViewItem();
            _items.Add(item);
            return new TreeViewItemBuilder(item);
        }
    }

    public class TreeViewItemBuilder : IHideObjectMembers
    {
        public TreeViewItemBuilder(TreeViewItem item)
        {
            Item = item;
        }

        public TreeViewItem Item { get; }

        public TreeViewItemBuilder Text(string text)
        {
            Item.Text = text;
            return this;
        }

        public TreeViewItemBuilder Value(string value)
        {
            Item.Value = value;
            return this;
        }

        public TreeViewItemBuilder Encoded(bool value)
        {
            Item.Encoded = value;
            return this;
        }

        public TreeViewItemBuilder Expanded(bool value)
        {
            Item.Expanded = value;
            return this;
        }

        public TreeViewItemBuilder HtmlAttributes(object attributes)
        {
            Item.HtmlAttributes.Merge(CommonHelper.ObjectToDictionary(attributes));
            return this;
        }

        public TreeViewItemBuilder Items(Action<TreeViewItemFactory> configure)
        {
            configure?.Invoke(new TreeViewItemFactory(Item.Items));
            return this;
        }
    }

    public class TreeViewBuilder<TModel> : ComponentBuilder<TreeView, TreeViewBuilder<TModel>, TModel>
    {
        public TreeViewBuilder(TreeView component, IHtmlHelper<TModel> htmlHelper)
            : base(component, htmlHelper)
        {
        }

        public TreeViewBuilder<TModel> Items(Action<TreeViewItemFactory> configure)
        {
            Guard.NotNull(configure, nameof(configure));
            configure(new TreeViewItemFactory(Component.Items));
            return this;
        }

        public TreeViewBuilder<TModel> BindTo(IEnumerable<TreeViewItem> items)
        {
            Component.Items.AddRange(items);
            return this;
        }

        /// <summary>
        /// The action that returns the children of a node (and the root nodes, when the tree has no items).
        /// </summary>
        public TreeViewBuilder<TModel> DataBinding(string action, string controller, object routeValues = null)
        {
            Component.SelectUrl = HtmlHelper.ViewContext.GetUrlHelper().Action(action, controller, routeValues);
            return this;
        }

        public TreeViewBuilder<TModel> ShowLines(bool value)
        {
            Component.ShowLines = value;
            return this;
        }

        public TreeViewBuilder<TModel> DragAndDrop(bool value)
        {
            Component.DragAndDrop = value;
            return this;
        }

        /// <param name="handler">Before each load. The handler may set <c>e.data</c> to an object posted with the request.</param>
        public TreeViewBuilder<TModel> OnDataBinding(string handler) => Event("dataBinding", handler);

        /// <param name="handler">A node was selected: <c>e.item</c> (the <c>li</c> element) and <c>e.value</c>.</param>
        public TreeViewBuilder<TModel> OnSelect(string handler) => Event("select", handler);

        /// <param name="handler">A node was dropped: <c>e.item</c>, <c>e.destinationItem</c> and <c>e.dropPosition</c> (<c>over</c>, <c>before</c> or <c>after</c>).</param>
        public TreeViewBuilder<TModel> OnNodeDropped(string handler) => Event("nodeDropped", handler);

        private TreeViewBuilder<TModel> Event(string name, string handler)
        {
            Component.ClientEvents[name] = handler;
            return this;
        }
    }

    public class TreeViewRenderer : ComponentRenderer<TreeView>
    {
        private static readonly JsonSerializerSettings _jsonSettings = new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            NullValueHandling = NullValueHandling.Ignore
        };

        protected override void WriteHtmlCore(HtmlTextWriter writer)
        {
            var tree = Component;

            tree.HtmlAttributes.AppendCssClass("sm-treeview");
            if (tree.ShowLines)
            {
                tree.HtmlAttributes.AppendCssClass("sm-treeview-lines");
            }

            writer.AddAttributes(tree.HtmlAttributes);
            writer.AddAttribute("data-sm-treeview", JsonConvert.SerializeObject(new
            {
                url = tree.SelectUrl,
                dragAndDrop = tree.DragAndDrop,
                events = tree.ClientEvents
            }, _jsonSettings));
            writer.RenderBeginTag("div");

            WriteItems(writer, tree.Items);

            writer.RenderEndTag();
        }

        protected virtual void WriteItems(HtmlTextWriter writer, IEnumerable<TreeViewItem> items)
        {
            writer.AddAttribute("class", "sm-treeview-group");
            writer.RenderBeginTag("ul");

            foreach (var item in items)
            {
                var hasChildren = item.Items.Count > 0 || item.LoadOnDemand;
                var attributes = new RouteValueDictionary(item.HtmlAttributes);

                attributes.AppendCssClass("sm-treeview-item");
                if (hasChildren)
                    attributes.AppendCssClass(item.Expanded ? "expanded" : "collapsed");
                if (!item.Enabled)
                    attributes.AppendCssClass("disabled");

                attributes["data-value"] = item.Value;
                if (item.LoadOnDemand && item.Items.Count == 0)
                    attributes["data-load-on-demand"] = "true";

                writer.AddAttributes(attributes);
                writer.RenderBeginTag("li");

                writer.AddAttribute("class", "sm-treeview-node");
                writer.RenderBeginTag("div");

                writer.AddAttribute("class", "sm-treeview-toggle" + (hasChildren ? "" : " invisible"));
                writer.RenderBeginTag("span");
                writer.RenderEndTag();

                if (item.ImageUrl.HasValue())
                {
                    writer.AddAttribute("class", "sm-treeview-image");
                    writer.AddAttribute("src", item.ImageUrl);
                    writer.AddAttribute("alt", "");
                    writer.RenderBeginTag("img");
                    writer.RenderEndTag();
                }

                if (item.Url.HasValue())
                    writer.AddAttribute("href", item.Url);
                writer.AddAttribute("class", "sm-treeview-text");
                writer.RenderBeginTag(item.Url.HasValue() ? "a" : "span");
                if (item.Encoded)
                    writer.WriteEncodedText(item.Text);
                else
                    writer.Write(item.Text);
                writer.RenderEndTag();

                writer.RenderEndTag(); // div.sm-treeview-node

                if (item.Items.Count > 0)
                {
                    WriteItems(writer, item.Items);
                }

                writer.RenderEndTag(); // li
            }

            writer.RenderEndTag(); // ul
        }
    }
}
