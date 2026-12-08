using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Bootstrap
{
    /// <summary>
    /// The scene's single entry point. On Awake it collects the services, starts them in
    /// <see cref="IGameService.StartPriority"/> order, and from then on drives every service's
    /// update from its own Update and LateUpdate, in <see cref="ITickService.TickPriority"/> order.
    /// Change a service's priorities in its Inspector; the defaults are in <see cref="ServicePriorities"/>.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class GameBootstrapper : MonoBehaviour
    {
        [Tooltip("Services to start. Leave empty to start every active IGameService in the scene.")]
        [SerializeField] private List<MonoBehaviour> services = new List<MonoBehaviour>();
        [Tooltip("Print the start and update order to the Console when the scene starts.")]
        [SerializeField] private bool logStartupOrder = true;

        private ServiceRunner runner;

        /// <summary>The registry of started services. Null before Awake.</summary>
        public ServiceRegistry Services => runner?.Registry;

        private void Awake()
        {
            runner = new ServiceRunner();
            runner.Start(CollectServices());
            if (logStartupOrder) Debug.Log(runner.Describe(), this);
        }

        private void Update() => runner?.Tick(Time.deltaTime);

        private void LateUpdate() => runner?.LateTick(Time.deltaTime);

        /// <summary>The services this bootstrapper would start, in no particular order.</summary>
        public List<IGameService> CollectServices()
        {
            var found = new List<IGameService>();
            if (services != null && services.Count > 0)
            {
                foreach (MonoBehaviour behaviour in services)
                {
                    if (behaviour is IGameService service) found.Add(service);
                    else if (behaviour != null) Debug.LogWarning("[Bootstrap] " + behaviour.GetType().Name + " is not an IGameService and was skipped.", behaviour);
                }
                return found;
            }

            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude))
            {
                if (behaviour is IGameService service) found.Add(service);
            }
            return found;
        }

        [ContextMenu("Log Service Order")]
        private void LogServiceOrder()
        {
            if (runner != null)
            {
                Debug.Log(runner.Describe(), this);
                return;
            }

            // Outside Play Mode: show the order the current priorities would give, without starting anything.
            Debug.Log(ServiceRunner.Preview(CollectServices()), this);
        }
    }
}
