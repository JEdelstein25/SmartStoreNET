using System;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace SmartStore.WebApi.Services.Swagger
{
    /// <summary>
    /// Sets parameter defaults: those of <see cref="SwaggerDefaultValueAttribute"/> on the action, and "v1" for the version of the api/{version} routes.
    /// </summary>
    public class SwaggerDefaultValueFilter : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            if (operation.Parameters == null)
                return;

            var customAttributes = context.MethodInfo.GetCustomAttributes<SwaggerDefaultValueAttribute>(true).ToList();

            foreach (var param in operation.Parameters)
            {
                if (param.Schema is not OpenApiSchema schema || schema.Default != null)
                    continue;

                // Set custom values specified via attribute.
                var customAttribute = customAttributes.FirstOrDefault(p => p.ParameterName == param.Name);
                if (customAttribute != null)
                {
                    schema.Default = JsonSerializer.SerializeToNode(customAttribute.Value);
                }
                // Set the version number for non-OData endpoints (attribute decoration not necessary).
                else if (param.In == ParameterLocation.Path && param.Name.IsCaseInsensitiveEqual("version"))
                {
                    schema.Default = "v1";
                }
            }
        }
    }

    public class SwaggerDefaultValueAttribute : Attribute
    {
        public SwaggerDefaultValueAttribute(string parameterName, object value)
        {
            ParameterName = parameterName;
            Value = value;
        }

        public string ParameterName { get; private set; }
        public object Value { get; set; }
    }
}
