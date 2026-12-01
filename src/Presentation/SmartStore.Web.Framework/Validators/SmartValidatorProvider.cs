using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.Extensions.DependencyInjection;

namespace SmartStore.Web.Framework.Validators
{
    /// <summary>
    /// Runs the FluentValidation validator named by a model's <see cref="ValidatorAttribute"/> during MVC model validation.
    /// The validator is created once per request from the request's services, because validators can depend on
    /// scoped services such as the working language. Add it to <c>MvcOptions.ModelValidatorProviders</c>.
    /// </summary>
    public class SmartValidatorProvider : IMetadataBasedModelValidatorProvider
    {
        public bool HasValidators(Type modelType, IList<object> validatorMetadata)
        {
            return GetAttribute(modelType) != null;
        }

        public void CreateValidators(ModelValidatorProviderContext context)
        {
            var attribute = GetAttribute(context.ModelMetadata.ModelType);
            if (attribute == null)
            {
                return;
            }

            context.Results.Add(new ValidatorItem(attribute)
            {
                Validator = new FluentModelValidator(attribute.ValidatorType),
                IsReusable = true
            });
        }

        private static ValidatorAttribute GetAttribute(Type modelType)
        {
            var attribute = (ValidatorAttribute)Attribute.GetCustomAttribute(modelType, typeof(ValidatorAttribute));
            return attribute?.ValidatorType != null ? attribute : null;
        }

        public static IValidator GetValidator(HttpContext httpContext, Type validatorType)
        {
            var cacheKey = "FluentValidator." + validatorType.FullName;
            if (!(httpContext.Items[cacheKey] is IValidator validator))
            {
                validator = (IValidator)ActivatorUtilities.CreateInstance(httpContext.RequestServices, validatorType);
                httpContext.Items[cacheKey] = validator;
            }

            return validator;
        }

        private class FluentModelValidator : IModelValidator
        {
            private readonly Type _validatorType;

            public FluentModelValidator(Type validatorType)
            {
                _validatorType = validatorType;
            }

            public IEnumerable<ModelValidationResult> Validate(ModelValidationContext context)
            {
                if (context.Model == null)
                {
                    return Enumerable.Empty<ModelValidationResult>();
                }

                var validator = GetValidator(context.ActionContext.HttpContext, _validatorType);
                var result = validator.Validate(new ValidationContext<object>(context.Model));

                return result.Errors.Select(x => new ModelValidationResult(x.PropertyName, x.ErrorMessage)).ToList();
            }
        }
    }
}
