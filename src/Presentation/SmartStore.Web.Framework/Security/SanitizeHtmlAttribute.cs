using System;

namespace SmartStore.Web.Framework.Security
{
    /// <summary>
    /// Marks a model property that accepts HTML. MVC 5 turned off request validation for it;
    /// ASP.NET Core has no request validation, so the attribute only documents the intent.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
    public class SanitizeHtmlAttribute : Attribute
    {
        public bool IsFragment { get; set; } = true;
    }
}
