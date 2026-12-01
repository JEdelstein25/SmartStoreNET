using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using Microsoft.AspNetCore.Routing;
using SmartStore.Collections;
using SmartStore.Utilities;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Admin.Infrastructure
{
    public partial class AdminMenu : MenuBase
    {
        public const string SitemapPath = "~/Administration/sitemap.config";

        // Attributes Telerik's XmlSiteMap read into SiteMapNode properties; every other attribute went to SiteMapNode.Attributes.
        private static readonly HashSet<string> _knownAttributes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "title", "visible", "route", "controller", "action", "url", "area",
            "lastModifiedAt", "changeFrequency", "updatePriority", "includeInSearchEngineIndex"
        };

        public override string Name => "Admin";

        public override bool ApplyPermissions => true;

        protected override string GetCacheKey()
        {
            var cacheKey = "{0}-{1}".FormatInvariant(
                Services.WorkContext.WorkingLanguage.Id,
                Services.WorkContext.CurrentCustomer.GetRolesIdent());

            return cacheKey;
        }

        protected override TreeNode<MenuItem> Build()
        {
            var doc = XDocument.Load(CommonHelper.MapPath(SitemapPath));
            var rootElement = doc.Root.Elements("siteMapNode").First();

            var rootNode = ConvertSitemapNodeToMenuItemNode(rootElement);

            Services.EventPublisher.Publish(new MenuBuiltEvent(Name, rootNode));

            return rootNode;
        }

        /// <summary>
        /// Reads sitemap.config as Telerik's XmlSiteMap did and converts it to menu items.
        /// </summary>
        public static TreeNode<MenuItem> ConvertSitemapNodeToMenuItemNode(XElement node)
        {
            var item = new MenuItem();
            var root = new TreeNode<MenuItem>(item);

            string Attr(string name) => node.Attribute(name)?.Value;

            var attributes = node.Attributes()
                .Where(x => !_knownAttributes.Contains(x.Name.LocalName))
                .ToDictionary(x => x.Name.LocalName, x => (object)x.Value, StringComparer.OrdinalIgnoreCase);

            var routeValues = new RouteValueDictionary();
            var first = node.Elements().FirstOrDefault();
            if (first != null && first.Name.LocalName == "routeValues")
            {
                foreach (var value in first.Elements())
                {
                    routeValues[value.Name.LocalName] = value.Value;
                }
            }

            if (Attr("area") != null)
            {
                routeValues["area"] = Attr("area");
            }

            var id = attributes.TryGetValue("id", out var idValue) ? idValue as string : string.Empty;
            root.Id = id;

            if (Attr("route").HasValue())
            {
                item.RouteName = Attr("route");
                item.RouteValues = routeValues;
            }
            else if (Attr("action").HasValue() && Attr("controller").HasValue())
            {
                item.ActionName = Attr("action");
                item.ControllerName = Attr("controller");
                item.RouteValues = routeValues;
            }
            else if (Attr("url").HasValue())
            {
                item.Url = Attr("url");
            }

            item.Id = id;
            item.Visible = !bool.TryParse(Attr("visible"), out var visible) || visible;
            item.Text = Attr("title");
            item.Attributes.Merge(attributes);

            if (attributes.ContainsKey("permissionNames"))
            {
                item.PermissionNames = attributes["permissionNames"] as string;
            }

            if (attributes.ContainsKey("resKey"))
            {
                item.ResKey = attributes["resKey"] as string;
            }

            if (attributes.ContainsKey("iconClass"))
            {
                item.Icon = attributes["iconClass"] as string;
            }

            if (attributes.ContainsKey("imageUrl"))
            {
                item.ImageUrl = attributes["imageUrl"] as string;
            }

            if (attributes.ContainsKey("isGroupHeader"))
            {
                item.IsGroupHeader = Boolean.Parse(attributes["isGroupHeader"] as string);
            }

            // Iterate children recursively.
            foreach (var childNode in node.Elements("siteMapNode"))
            {
                var childTreeNode = ConvertSitemapNodeToMenuItemNode(childNode);
                root.Append(childTreeNode);
            }

            return root;
        }
    }
}
