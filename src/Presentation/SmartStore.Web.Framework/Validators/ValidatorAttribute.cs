using System;

namespace SmartStore.Web.Framework.Validators
{
    /// <summary>
    /// Names the FluentValidation validator that MVC runs for a model, as FluentValidation 7's attribute of the same name did
    /// (FluentValidation 9 removed it). <see cref="SmartValidatorProvider"/> creates the validator from the request's services.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, AllowMultiple = false)]
    public sealed class ValidatorAttribute : Attribute
    {
        public ValidatorAttribute(Type validatorType)
        {
            ValidatorType = validatorType;
        }

        public Type ValidatorType { get; }
    }
}
