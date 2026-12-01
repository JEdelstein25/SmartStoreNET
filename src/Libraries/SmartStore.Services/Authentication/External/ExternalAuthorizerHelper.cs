//Contributor:  Nicholas Mayne

using System;
using Microsoft.AspNetCore.Http;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using SmartStore.Core.Infrastructure;

namespace SmartStore.Services.Authentication.External
{
    public static partial class ExternalAuthorizerHelper
    {
        private const string SessionKey = "sm.externalauth.parameters";

        // The parameter types are [Serializable] and keep state in private fields
        // (e.g. claims added by a provider), so serialize fields like the binary formatter did.
        private static readonly JsonSerializerSettings _jsonSettings = new JsonSerializerSettings
        {
            ContractResolver = new DefaultContractResolver { IgnoreSerializableAttribute = false },
            TypeNameHandling = TypeNameHandling.None
        };

        private static ISession GetSession()
        {
            var httpContext = EngineContext.Current.Resolve<IHttpContextAccessor>().HttpContext;
            return httpContext?.Session;
        }

        public static void StoreParametersForRoundTrip(OpenAuthenticationParameters parameters)
        {
            var session = GetSession();
            if (session == null)
                return;

            if (parameters == null)
            {
                session.Remove(SessionKey);
                return;
            }

            var envelope = new ParametersEnvelope
            {
                Type = parameters.GetType().AssemblyQualifiedName,
                Data = JsonConvert.SerializeObject(parameters, _jsonSettings)
            };

            session.SetString(SessionKey, JsonConvert.SerializeObject(envelope));
        }

        public static OpenAuthenticationParameters RetrieveParametersFromRoundTrip(bool removeOnRetrieval)
        {
            var session = GetSession();
            var json = session?.GetString(SessionKey);
            if (json == null)
                return null;

            if (removeOnRetrieval)
                RemoveParameters();

            var envelope = JsonConvert.DeserializeObject<ParametersEnvelope>(json);
            var type = envelope?.Type == null ? null : Type.GetType(envelope.Type, false);

            // Only materialize types that derive from OpenAuthenticationParameters.
            if (type == null || !typeof(OpenAuthenticationParameters).IsAssignableFrom(type))
                return null;

            return JsonConvert.DeserializeObject(envelope.Data, type, _jsonSettings) as OpenAuthenticationParameters;
        }

        public static void RemoveParameters()
        {
            var session = GetSession();
            session?.Remove(SessionKey);
        }

        private class ParametersEnvelope
        {
            public string Type { get; set; }
            public string Data { get; set; }
        }
    }
}
