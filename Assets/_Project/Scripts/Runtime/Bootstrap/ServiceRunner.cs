using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Hordebreak.Bootstrap
{
    /// <summary>
    /// The bootstrap logic without the MonoBehaviour, so it can be unit tested:
    /// register every service, initialise them by <see cref="IGameService.StartPriority"/>,
    /// then tick them by <see cref="ITickService.TickPriority"/>. One failing service logs
    /// its exception and the rest carry on, the same way Unity isolates errors per script.
    /// </summary>
    public sealed class ServiceRunner
    {
        private readonly List<IGameService> startOrder = new List<IGameService>();
        private readonly List<ITickService> ticks = new List<ITickService>();
        private readonly List<ILateTickService> lateTicks = new List<ILateTickService>();

        public ServiceRegistry Registry { get; } = new ServiceRegistry();
        public IReadOnlyList<IGameService> StartOrder => startOrder;
        public IReadOnlyList<ITickService> TickOrder => ticks;
        public IReadOnlyList<ILateTickService> LateTickOrder => lateTicks;
        public bool IsStarted { get; private set; }

        public void Start(IEnumerable<IGameService> services)
        {
            if (IsStarted) throw new InvalidOperationException("The services have already been started.");
            IsStarted = true;

            // 1. Register everything first, so any service can find any other during Initialize.
            //    A second service of the same type is reported and left out.
            foreach (IGameService service in SortForStart(services))
            {
                try
                {
                    Registry.Register(service);
                    startOrder.Add(service);
                }
                catch (InvalidOperationException e)
                {
                    Debug.LogException(e, service as UnityEngine.Object);
                }
            }

            // 2. Initialise in start order.
            foreach (IGameService service in startOrder)
            {
                try
                {
                    service.Initialize(Registry);
                }
                catch (Exception e)
                {
                    Debug.LogException(e, service as UnityEngine.Object);
                }
            }

            // 3. Fix the per-frame order.
            ticks.AddRange(SortForTick(startOrder.OfType<ITickService>()));
            lateTicks.AddRange(SortForLateTick(startOrder.OfType<ILateTickService>()));
        }

        public void Tick(float deltaTime)
        {
            for (int i = 0; i < ticks.Count; i++)
            {
                ITickService service = ticks[i];
                if (!IsActive(service)) continue;
                try
                {
                    service.Tick(deltaTime);
                }
                catch (Exception e)
                {
                    Debug.LogException(e, service as UnityEngine.Object);
                }
            }
        }

        public void LateTick(float deltaTime)
        {
            for (int i = 0; i < lateTicks.Count; i++)
            {
                ILateTickService service = lateTicks[i];
                if (!IsActive(service)) continue;
                try
                {
                    service.LateTick(deltaTime);
                }
                catch (Exception e)
                {
                    Debug.LogException(e, service as UnityEngine.Object);
                }
            }
        }

        /// <summary>A readable table of this runner's start and update order, for the Console.</summary>
        public string Describe() => Describe(startOrder, ticks, lateTicks);

        /// <summary>The order these services would start and update in, without starting them.</summary>
        public static string Preview(IEnumerable<IGameService> services)
        {
            List<IGameService> sorted = SortForStart(services).ToList();
            return Describe(sorted, SortForTick(sorted.OfType<ITickService>()).ToList(),
                SortForLateTick(sorted.OfType<ILateTickService>()).ToList());
        }

        // Stable sorts: priority, then type name, so equal priorities still run in a fixed order.
        public static IEnumerable<IGameService> SortForStart(IEnumerable<IGameService> services) =>
            services.Where(s => s != null).Distinct().OrderBy(s => s.StartPriority).ThenBy(Name, StringComparer.Ordinal);

        public static IEnumerable<ITickService> SortForTick(IEnumerable<ITickService> services) =>
            services.OrderBy(s => s.TickPriority).ThenBy(Name, StringComparer.Ordinal);

        public static IEnumerable<ILateTickService> SortForLateTick(IEnumerable<ILateTickService> services) =>
            services.OrderBy(s => s.LateTickPriority).ThenBy(Name, StringComparer.Ordinal);

        private static string Describe(IReadOnlyList<IGameService> starts, IReadOnlyList<ITickService> updates,
            IReadOnlyList<ILateTickService> lateUpdates)
        {
            var text = new StringBuilder();
            text.Append("[Bootstrap] ").Append(starts.Count).Append(" services, in start order:\n");
            for (int i = 0; i < starts.Count; i++)
            {
                text.Append("  ").Append(i + 1).Append(". ").Append(Name(starts[i]))
                    .Append("  (start ").Append(starts[i].StartPriority).Append(")\n");
            }

            text.Append("Update order: ").Append(string.Join(" > ", updates.Select(t => Name(t) + " " + t.TickPriority)));
            if (lateUpdates.Count > 0)
            {
                text.Append("\nLate update order: ").Append(string.Join(" > ", lateUpdates.Select(t => Name(t) + " " + t.LateTickPriority)));
            }
            return text.ToString();
        }

        private static string Name(object service) => service.GetType().Name;

        // A disabled component or inactive GameObject is skipped, as Unity would skip its Update.
        private static bool IsActive(object service)
        {
            return !(service is Behaviour behaviour) || behaviour.isActiveAndEnabled;
        }
    }
}
