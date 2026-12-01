using System.Linq;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace SmartStore.Web.Framework.Modelling
{
    /// <summary>
    /// Adds the custom attributes of a model (implementing <see cref="IModelAttribute"/>) to <c>ModelMetadata.AdditionalValues</c>,
    /// so that they can be retrieved later, and takes display names from <see cref="SmartResourceDisplayName"/>.
    /// Add it to <c>MvcOptions.ModelMetadataDetailsProviders</c> after the data annotations provider.
    /// </summary>
    public class SmartMetadataProvider : IDisplayMetadataProvider
    {
        public void CreateDisplayMetadata(DisplayMetadataProviderContext context)
        {
            var metadata = context.DisplayMetadata;

            foreach (var attr in context.Attributes.OfType<IModelAttribute>())
            {
                if (metadata.AdditionalValues.ContainsKey(attr.Name))
                {
                    throw new SmartException("There is already an attribute with the name of '{0}' on this model.".FormatCurrent(attr.Name));
                }

                metadata.AdditionalValues.Add(attr.Name, attr is AdditionalMetadataAttribute additional ? additional.Value : attr);

                if (attr is SmartResourceDisplayName displayName)
                {
                    // Evaluated whenever the display name is needed, in the working language of that request.
                    metadata.DisplayName = () => displayName.DisplayName;
                }
            }
        }
    }
}
