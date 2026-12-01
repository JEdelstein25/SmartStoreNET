using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace SmartStore.WebApi.Services.Swagger
{
    /// <summary>
    /// Formerly added the OData routes, which Swashbuckle.Core did not see (https://github.com/domaindrivendev/Swashbuckle/issues/149).
    /// ASP.NET Core OData describes them to the API explorer, so this now
    /// <list type="bullet">
    /// <item>keeps one path per action: OData routes an action under several equivalent templates, such as Products({key}) and Products/{key},
    /// Products/Default.Search and Products/Search;</item>
    /// <item>offers the OData query options ($filter, $select and so on) on the GET actions that apply them.</item>
    /// </list>
    /// </summary>
    public class SwaggerOdataDocumentFilter : IDocumentFilter
    {
        private static readonly (string Name, string Description, JsonSchemaType Type)[] _queryOptions =
        {
            ("$filter", "Filters the results, such as Name eq 'Shirt'.", JsonSchemaType.String),
            ("$select", "Comma-separated properties to return.", JsonSchemaType.String),
            ("$expand", "Comma-separated navigation properties to include.", JsonSchemaType.String),
            ("$orderby", "Comma-separated properties to sort by, each optionally followed by asc or desc.", JsonSchemaType.String),
            ("$top", "Returns at most this many results. The merchant limits the maximum.", JsonSchemaType.Integer),
            ("$skip", "Skips this many results.", JsonSchemaType.Integer),
            ("$count", "Includes the total count of the results.", JsonSchemaType.Boolean)
        };

        public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
        {
            RemoveEquivalentPaths(swaggerDoc, context);

            foreach (var api in context.ApiDescriptions)
            {
                if (api.ActionDescriptor is not ControllerActionDescriptor action || api.RelativePath == null || api.HttpMethod == null)
                    continue;

                if (!swaggerDoc.Paths.TryGetValue("/" + api.RelativePath.TrimEnd('/'), out var pathItem) || pathItem.Operations == null)
                    continue;

                if (!pathItem.Operations.TryGetValue(new HttpMethod(api.HttpMethod), out var operation))
                    continue;

                if (AppliesQueryOptions(action) && api.HttpMethod.Equals("GET", StringComparison.OrdinalIgnoreCase))
                {
                    operation.Parameters ??= new List<IOpenApiParameter>();

                    foreach (var (name, description, type) in _queryOptions)
                    {
                        if (operation.Parameters.Any(x => x.Name == name))
                            continue;

                        operation.Parameters.Add(new OpenApiParameter
                        {
                            Name = name,
                            In = ParameterLocation.Query,
                            Description = description,
                            Schema = new OpenApiSchema { Type = type }
                        });
                    }
                }
            }
        }

        private static void RemoveEquivalentPaths(OpenApiDocument swaggerDoc, DocumentFilterContext context)
        {
            // OData gives each template its own action descriptor, so equivalent templates are found by their normalized path.
            var redundant = context.ApiDescriptions
                .Where(x => x.RelativePath != null && x.HttpMethod != null)
                .GroupBy(x => (Normalize(x.RelativePath), x.HttpMethod.ToUpperInvariant()))
                .SelectMany(g => g
                    .OrderBy(x => x.RelativePath == g.Key.Item1 ? 0 : 1)
                    .ThenBy(x => x.RelativePath, StringComparer.Ordinal)
                    .Skip(1));

            foreach (var api in redundant)
            {
                var path = "/" + api.RelativePath.TrimEnd('/');
                if (swaggerDoc.Paths.TryGetValue(path, out var pathItem) && pathItem.Operations != null)
                {
                    pathItem.Operations.Remove(new HttpMethod(api.HttpMethod));
                    if (pathItem.Operations.Count == 0)
                    {
                        swaggerDoc.Paths.Remove(path);
                    }
                }
            }
        }

        /// <summary>
        /// Products/{key}/Default.FinalPrice becomes Products({key})/FinalPrice.
        /// </summary>
        private static string Normalize(string path)
        {
            return path
                .Replace("/{key}", "({key})")
                .Replace("/{relatedKey}", "({relatedKey})")
                .Replace("/Default.", "/", StringComparison.OrdinalIgnoreCase)
                .TrimEnd('/');
        }

        /// <summary>
        /// Actions that return IQueryable or SingleResult get <see cref="EnableQueryAttribute"/> from WebApiControllerConvention or declare it.
        /// </summary>
        private static bool AppliesQueryOptions(ControllerActionDescriptor action)
        {
            return action.FilterDescriptors.Any(x => x.Filter is EnableQueryAttribute);
        }
    }
}
