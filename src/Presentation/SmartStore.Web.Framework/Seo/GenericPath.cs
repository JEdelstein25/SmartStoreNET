using System;

namespace SmartStore.Web.Framework.Seo
{
    /// <summary>
    /// The controller action that handles the SEO slugs (URL records) of one entity type, e.g. "Product" with Product/ProductDetails.
    /// </summary>
    public class GenericPath : IComparable<GenericPath>, IEquatable<GenericPath>
    {
        public string EntityName { get; set; }
        public string IdParamName { get; set; }
        public int Order { get; set; }

        public string Controller { get; set; }
        public string Action { get; set; }

        /// <summary>
        /// The URL pattern that generates this entity's links, e.g. "{SeName}". It is mapped as a named localized route
        /// (<see cref="GenericPathRouteExtensions.MapGenericPathUrls"/>) that only generates links; the slug route matches.
        /// </summary>
        public string Pattern { get; set; }

        public int CompareTo(GenericPath other)
        {
            return this.Order.CompareTo(other.Order);
        }

        public bool Equals(GenericPath other)
        {
            return other != null && this.EntityName.IsCaseInsensitiveEqual(other.EntityName);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as GenericPath);
        }

        public override int GetHashCode()
        {
            return this.EntityName.ToLowerInvariant().GetHashCode();
        }
    }
}
