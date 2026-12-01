using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace SmartStore.Web.Framework.Session
{
    /// <summary>
    /// Resolves <c>$type</c> names in session data against an allow-list: types from SmartStore.* assemblies,
    /// types from plugin assemblies, primitives and generic collections of allowed types. Any other type fails closed.
    /// Types are resolved against already loaded assemblies only, never by probing, so plugin assemblies
    /// in a custom <see cref="AssemblyLoadContext"/> resolve as well.
    /// </summary>
    public sealed class SessionSerializationBinder : ISerializationBinder
    {
        private static readonly Assembly _coreLib = typeof(object).Assembly;
        private static readonly Assembly[] _collectionAssemblies = new[] { _coreLib, typeof(LinkedList<>).Assembly }.Distinct().ToArray();

        private static readonly HashSet<Type> _allowedSystemTypes = new HashSet<Type>
        {
            typeof(string),
            typeof(decimal),
            typeof(DateTime),
            typeof(DateTimeOffset),
            typeof(TimeSpan),
            typeof(Guid),
            typeof(Nullable<>)
        };

        private readonly Func<IEnumerable<Assembly>> _pluginAssemblies;

        /// <param name="pluginAssemblies">
        /// Returns the plugin assemblies whose types may be stored in session. Called on every lookup,
        /// so plugins loaded after startup are seen.
        /// </param>
        public SessionSerializationBinder(Func<IEnumerable<Assembly>> pluginAssemblies)
        {
            _pluginAssemblies = pluginAssemblies ?? (() => Enumerable.Empty<Assembly>());
        }

        public void BindToName(Type serializedType, out string assemblyName, out string typeName)
        {
            assemblyName = serializedType.Assembly.FullName;
            typeName = serializedType.FullName;
        }

        public Type BindToType(string assemblyName, string typeName)
        {
            var qualifiedName = assemblyName.IsEmpty() ? typeName : typeName + ", " + assemblyName;
            var plugins = _pluginAssemblies().ToArray();

            Type type;
            try
            {
                // The resolvers are also called for each generic argument.
                type = Type.GetType(
                    qualifiedName,
                    name => FindLoadedAssembly(name, plugins),
                    (assembly, name, ignoreCase) => (assembly ?? _coreLib).GetType(name, false, ignoreCase),
                    throwOnError: true);
            }
            catch (Exception ex)
            {
                throw new JsonSerializationException($"Type '{qualifiedName}' cannot be resolved from session state.", ex);
            }

            if (!IsAllowed(type, plugins))
            {
                throw new JsonSerializationException($"Type '{qualifiedName}' is not allowed in session state.");
            }

            return type;
        }

        private static Assembly FindLoadedAssembly(AssemblyName name, Assembly[] plugins)
        {
            return plugins.FirstOrDefault(x => AssemblyName.ReferenceMatchesDefinition(name, x.GetName()))
                ?? AssemblyLoadContext.Default.Assemblies.FirstOrDefault(x => AssemblyName.ReferenceMatchesDefinition(name, x.GetName()));
        }

        private static bool IsAllowed(Type type, Assembly[] plugins)
        {
            if (type.IsArray)
            {
                return IsAllowed(type.GetElementType(), plugins);
            }

            if (type.IsGenericType && !type.IsGenericTypeDefinition)
            {
                return IsAllowed(type.GetGenericTypeDefinition(), plugins) && type.GetGenericArguments().All(x => IsAllowed(x, plugins));
            }

            if (type.IsPrimitive || _allowedSystemTypes.Contains(type))
            {
                return true;
            }

            var assembly = type.Assembly;

            if (type.Namespace == "System.Collections.Generic" && _collectionAssemblies.Contains(assembly))
            {
                return true;
            }

            return assembly.GetName().Name.StartsWith("SmartStore.", StringComparison.Ordinal) || plugins.Contains(assembly);
        }
    }
}
