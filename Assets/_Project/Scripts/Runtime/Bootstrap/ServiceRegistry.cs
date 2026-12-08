using System;
using System.Collections.Generic;

namespace Hordebreak.Bootstrap
{
    /// <summary>
    /// Finds services by type. Filled by the bootstrapper before any service is initialised,
    /// and passed to each <see cref="IGameService.Initialize"/>: services ask for what they
    /// need instead of reaching for statics or searching the scene.
    /// </summary>
    public sealed class ServiceRegistry
    {
        private readonly Dictionary<Type, object> services = new Dictionary<Type, object>();

        public int Count => services.Count;

        /// <summary>Registers a service under its concrete type. Only one service per type.</summary>
        public void Register(object service)
        {
            if (service == null) throw new ArgumentNullException(nameof(service));

            Type type = service.GetType();
            if (services.ContainsKey(type))
            {
                throw new InvalidOperationException("A " + type.Name + " is already registered. Keep one per scene.");
            }
            services.Add(type, service);
        }

        /// <summary>Returns the service of type <typeparamref name="T"/>, or throws a clear error if there is none.</summary>
        public T Get<T>() where T : class
        {
            if (TryGet(out T service)) return service;
            throw new InvalidOperationException("No " + typeof(T).Name + " is registered. Add it to the scene, next to the GameBootstrapper's other services.");
        }

        public bool TryGet<T>(out T service) where T : class
        {
            if (services.TryGetValue(typeof(T), out object found))
            {
                service = (T)found;
                return true;
            }

            service = null;
            return false;
        }
    }
}
