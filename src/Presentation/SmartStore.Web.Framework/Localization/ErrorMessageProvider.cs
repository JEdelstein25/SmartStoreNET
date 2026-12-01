using System;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace SmartStore.Web.Framework.Localization
{
    /// <summary>
    /// Localizes MVC's model binding error messages (a value that cannot be converted, a missing value)
    /// with the <c>PropertyValueInvalid</c> and <c>PropertyValueRequired</c> resources, such as those in SmartStore.Web's MvcLocalization.resx.
    /// </summary>
    public static class ErrorMessageProvider
    {
        /// <param name="messageProvider"><c>MvcOptions.ModelBindingMessageProvider</c>.</param>
        /// <param name="getResource">Returns the resource for a name in the current UI culture, or <c>null</c> to keep MVC's message.</param>
        public static void Configure(DefaultModelBindingMessageProvider messageProvider, Func<string, string> getResource)
        {
            Guard.NotNull(messageProvider, nameof(messageProvider));
            Guard.NotNull(getResource, nameof(getResource));

            var invalid = messageProvider.AttemptedValueIsInvalidAccessor;
            messageProvider.SetAttemptedValueIsInvalidAccessor((value, displayName) =>
                Format(getResource("PropertyValueInvalid"), value, displayName) ?? invalid(value, displayName));

            var nonPropertyInvalid = messageProvider.NonPropertyAttemptedValueIsInvalidAccessor;
            messageProvider.SetNonPropertyAttemptedValueIsInvalidAccessor(value =>
                Format(getResource("PropertyValueInvalid"), value, string.Empty) ?? nonPropertyInvalid(value));

            var required = messageProvider.ValueMustNotBeNullAccessor;
            messageProvider.SetValueMustNotBeNullAccessor(value =>
                Format(getResource("PropertyValueRequired"), value, string.Empty) ?? required(value));

            var missing = messageProvider.MissingKeyOrValueAccessor;
            messageProvider.SetMissingKeyOrValueAccessor(() =>
                Format(getResource("PropertyValueRequired"), null, string.Empty) ?? missing());
        }

        private static string Format(string resource, object incomingValue, string displayName)
        {
            return resource == null ? null : string.Format(CultureInfo.CurrentCulture, resource, incomingValue, displayName);
        }
    }
}
