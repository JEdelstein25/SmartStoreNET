using System;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.Validators;

namespace SmartStore.Web.Framework.Modelling
{
    public static class SmartMvcBuilderExtensions
    {
        /// <summary>
        /// Adds SmartStore's model binding, display metadata and FluentValidation to MVC, as Global.asax did on MVC 5.
        /// </summary>
        /// <param name="getErrorResource">
        /// Returns the model binding error resources (<c>PropertyValueInvalid</c>, <c>PropertyValueRequired</c>) in the current UI culture,
        /// such as SmartStore.Web's MvcLocalization; <c>null</c> keeps MVC's messages.
        /// </param>
        public static IMvcBuilder AddSmartModelBinding(this IMvcBuilder builder, Func<string, string> getErrorResource = null)
        {
            Guard.NotNull(builder, nameof(builder));

            // Configure, not PostConfigure: MVC's HasValidatorsValidationMetadataProvider takes the validator providers in its own PostConfigure.
            // MVC's binders and the data annotations metadata provider are already added, so ours go before and after them.
            builder.Services.Configure<MvcOptions>(options =>
            {
                options.ModelBinderProviders.Insert(0, new SmartModelBinderProvider());
                options.ModelMetadataDetailsProviders.Add(new SmartMetadataProvider());
                options.ModelValidatorProviders.Add(new SmartValidatorProvider());

                if (getErrorResource != null)
                {
                    ErrorMessageProvider.Configure(options.ModelBindingMessageProvider, getErrorResource);
                }
            });

            ConfigureFluentValidation();

            return builder;
        }

        private static void ConfigureFluentValidation()
        {
            // Setup custom resources
            ValidatorOptions.Global.LanguageManager = new ValidatorLanguageManager();

            // Property names in messages come from SmartResourceDisplayName.
            if (!(ValidatorOptions.Global.DisplayNameResolver.Target is SmartDisplayNameResolver))
            {
                ValidatorOptions.Global.DisplayNameResolver = new SmartDisplayNameResolver(ValidatorOptions.Global.DisplayNameResolver).Resolve;
            }
        }

        private class SmartDisplayNameResolver
        {
            private readonly Func<Type, System.Reflection.MemberInfo, System.Linq.Expressions.LambdaExpression, string> _original;

            public SmartDisplayNameResolver(Func<Type, System.Reflection.MemberInfo, System.Linq.Expressions.LambdaExpression, string> original)
            {
                _original = original;
            }

            public string Resolve(Type type, System.Reflection.MemberInfo member, System.Linq.Expressions.LambdaExpression expression)
            {
                var name = member?.GetAttribute<SmartResourceDisplayName>(true)?.DisplayName;
                return name ?? _original(type, member, expression);
            }
        }
    }
}
