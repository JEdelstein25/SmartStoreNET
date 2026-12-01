using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SmartStore.Web.Framework.Modelling
{
    /// <summary>
    /// Binds a comma-separated value, such as <c>ids=1,2,3</c>, to an array or list of convertible values.
    /// Use it with <c>[ModelBinder(typeof(CommaSeparatedModelBinder))]</c> on a property or action parameter.
    /// </summary>
    public class CommaSeparatedModelBinder : IModelBinder
    {
        public Task BindModelAsync(ModelBindingContext bindingContext)
        {
            var type = bindingContext.ModelType;
            var valueType = type.IsArray ? type.GetElementType() : type.GetGenericArguments().FirstOrDefault();
            var result = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);

            if (result == ValueProviderResult.None || valueType == null || !typeof(IEnumerable).IsAssignableFrom(type) || !typeof(IConvertible).IsAssignableFrom(valueType))
            {
                return Task.CompletedTask;
            }

            bindingContext.ModelState.SetModelValue(bindingContext.ModelName, result);

            var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(valueType));

            try
            {
                foreach (var value in result.Values.SelectMany(x => x.Split(',')))
                {
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        list.Add(Convert.ChangeType(value.Trim(), valueType, result.Culture));
                    }
                }
            }
            catch (Exception ex) when (ex is FormatException || ex is InvalidCastException || ex is OverflowException)
            {
                bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, ex, bindingContext.ModelMetadata);
                return Task.CompletedTask;
            }

            object model = list;
            if (type.IsArray)
            {
                var array = Array.CreateInstance(valueType, list.Count);
                list.CopyTo(array, 0);
                model = array;
            }

            bindingContext.Result = ModelBindingResult.Success(model);
            return Task.CompletedTask;
        }
    }
}
