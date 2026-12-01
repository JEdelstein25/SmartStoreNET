using System;

namespace SmartStore.Web.Framework.Modelling
{
    /// <summary>
    /// Replaces MVC 5's System.Web.Mvc.AdditionalMetadataAttribute: <see cref="SmartMetadataProvider"/> puts <see cref="Value"/>
    /// into <c>ModelMetadata.AdditionalValues</c> under <see cref="Name"/>, where editor templates read it with GetMetadata.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Class, AllowMultiple = true)]
    public sealed class AdditionalMetadataAttribute : Attribute, IModelAttribute
    {
        public AdditionalMetadataAttribute(string name, object value)
        {
            Guard.NotEmpty(name, nameof(name));

            Name = name;
            Value = value;
        }

        public string Name { get; }

        public object Value { get; }
    }
}
