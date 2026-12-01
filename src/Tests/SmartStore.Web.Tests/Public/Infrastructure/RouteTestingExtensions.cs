using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using NUnit.Framework;

namespace SmartStore.Web.Tests.Public.Infrastructure
{
    /// <summary>
    /// Asserts which controller action endpoint routing selected for a request, and the values its parameters bind from the URL.
    /// <example>
    /// Route("~/boards/topic/11/test-topic-slug/page/2").ShouldMapTo&lt;BoardsController&gt;(c => c.Topic(11, 2));
    /// </example>
    /// </summary>
    public static class RouteTestingExtensions
    {
        /// <summary>
        /// Asserts that the request selected exactly the action method called in <paramref name="action"/> (controller, action name
        /// and overload), and that each argument equals the value its parameter gets from the route values or the query string.
        /// A parameter the URL does not supply gets its default value, as model binding gives it. Pass null for a complex model parameter.
        /// </summary>
        public static HttpContext ShouldMapTo<TController>(this HttpContext context, Expression<Action<TController>> action)
            where TController : ControllerBase
        {
            var url = context.Request.Path + context.Request.QueryString;
            var descriptor = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
            Assert.That(descriptor, Is.Not.Null, $"The URL '{url}' did not match any controller action.");

            var methodCall = (MethodCallExpression)action.Body;
            var expectedMethod = methodCall.Method;
            var actualMethod = descriptor.MethodInfo;

            Assert.That(descriptor.ControllerTypeInfo.AsType(), Is.EqualTo(typeof(TController)), $"Controller of '{url}'.");
            Assert.That(
                actualMethod.Module == expectedMethod.Module && actualMethod.MetadataToken == expectedMethod.MetadataToken,
                Is.True,
                $"The URL '{url}' maps to {actualMethod.DeclaringType.Name}.{actualMethod.Name}({FormatParameters(actualMethod)}), " +
                $"expected {expectedMethod.DeclaringType.Name}.{expectedMethod.Name}({FormatParameters(expectedMethod)}).");

            var parameters = expectedMethod.GetParameters();
            for (var i = 0; i < methodCall.Arguments.Count; i++)
            {
                var param = parameters[i];
                var expectedValue = Evaluate(methodCall.Arguments[i]);
                var type = Nullable.GetUnderlyingType(param.ParameterType) ?? param.ParameterType;
                var converter = TypeDescriptor.GetConverter(type);

                if (!converter.CanConvertFrom(typeof(string)))
                {
                    // A complex model binds from the form or several values; its expectation stays null.
                    Assert.That(expectedValue, Is.Null, $"Parameter '{param.Name}' of {expectedMethod.Name} is a complex type: pass null.");
                    continue;
                }

                var rawValue = GetRawValue(context, param.Name);
                object actualValue;
                if (string.IsNullOrEmpty(rawValue))
                {
                    actualValue = param.HasDefaultValue
                        ? param.DefaultValue
                        : (param.ParameterType.IsValueType && Nullable.GetUnderlyingType(param.ParameterType) == null ? Activator.CreateInstance(param.ParameterType) : null);
                }
                else
                {
                    actualValue = converter.ConvertFromInvariantString(rawValue);
                }

                Assert.That(
                    actualValue,
                    Is.EqualTo(expectedValue),
                    $"Value for parameter '{param.Name}' of '{url}' did not match (raw value '{rawValue}').");
            }

            return context;
        }

        private static string GetRawValue(HttpContext context, string name)
        {
            if (context.Request.RouteValues.TryGetValue(name, out var value) && value != null)
            {
                return Convert.ToString(value, CultureInfo.InvariantCulture);
            }

            return context.Request.Query.TryGetValue(name, out var queryValue) ? queryValue.ToString() : null;
        }

        private static object Evaluate(Expression expression)
        {
            // (bool?)null or a boxed argument: compare the operand's value.
            if (expression.NodeType == ExpressionType.Convert && expression is UnaryExpression unary)
            {
                expression = unary.Operand;
            }

            return expression is ConstantExpression constant
                ? constant.Value
                : Expression.Lambda(expression).Compile().DynamicInvoke();
        }

        private static string FormatParameters(MethodInfo method)
        {
            return string.Join(", ", Array.ConvertAll(method.GetParameters(), p => p.ParameterType.Name + " " + p.Name));
        }
    }
}
