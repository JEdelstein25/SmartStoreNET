using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using SmartStore.ComponentModel;
using SmartStore.Core.Plugins;

namespace SmartStore.Web.Framework.Session
{
    /// <summary>
    /// Serializes objects kept in <see cref="Microsoft.AspNetCore.Http.ISession"/>, which stores bytes.
    /// Values typed as <see cref="object"/> keep their concrete type through <c>$type</c>, which
    /// <see cref="SessionSerializationBinder"/> restricts to SmartStore and plugin types, primitives and collections.
    /// </summary>
    /// <remarks>
    /// JSON has no integer or GUID types of its own: in a slot typed as <see cref="object"/>, an <see cref="int"/>
    /// comes back as <see cref="long"/> and a <see cref="Guid"/> as <see cref="string"/>. Decimals stay decimals.
    /// </remarks>
    public class SessionObjectSerializer
    {
        private readonly JsonSerializerSettings _settings;

        /// <summary>
        /// The serializer for the running application. Its allow-list includes <see cref="PluginManager.PluginAssemblies"/>.
        /// </summary>
        public static SessionObjectSerializer Default { get; } = new SessionObjectSerializer(() => PluginManager.PluginAssemblies);

        public SessionObjectSerializer(Func<IEnumerable<Assembly>> pluginAssemblies)
        {
            _settings = new JsonSerializerSettings
            {
                ContractResolver = new SessionContractResolver(),
                TypeNameHandling = TypeNameHandling.Auto,
                TypeNameAssemblyFormatHandling = TypeNameAssemblyFormatHandling.Simple,
                SerializationBinder = new SessionSerializationBinder(pluginAssemblies),
                ObjectCreationHandling = ObjectCreationHandling.Replace,
                FloatParseHandling = FloatParseHandling.Decimal,
                MaxDepth = 32
            };
        }

        /// <param name="type">The type the value is read back as. Pass <see cref="object"/> to record the concrete type.</param>
        public byte[] Serialize(object value, Type type)
        {
            return Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(value, type, _settings));
        }

        public object Deserialize(byte[] data, Type type)
        {
            return JsonConvert.DeserializeObject(Encoding.UTF8.GetString(data), type, _settings);
        }

        /// <summary>
        /// Also writes properties with non-public setters, such as <c>PayPalSessionData.OrderGuid</c>.
        /// </summary>
        private class SessionContractResolver : SmartContractResolver
        {
            protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
            {
                var property = base.CreateProperty(member, memberSerialization);

                if (!property.Writable && member is PropertyInfo pi && pi.GetSetMethod(true) != null)
                {
                    property.Writable = true;
                }

                return property;
            }
        }
    }
}
