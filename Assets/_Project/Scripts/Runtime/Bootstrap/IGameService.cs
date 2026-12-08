namespace Hordebreak.Bootstrap
{
    /// <summary>
    /// A system started by the <see cref="GameBootstrapper"/>. Every service is registered
    /// before any is initialised, so <see cref="Initialize"/> can look up any other service;
    /// services are then initialised one by one, lowest <see cref="StartPriority"/> first.
    /// Do start-up work here instead of in Awake or Start.
    /// </summary>
    public interface IGameService
    {
        /// <summary>Lower starts first. Ties start in type-name order.</summary>
        int StartPriority { get; }

        void Initialize(ServiceRegistry services);
    }

    /// <summary>A service updated every frame by the bootstrapper, lowest <see cref="TickPriority"/> first.</summary>
    public interface ITickService
    {
        int TickPriority { get; }

        void Tick(float deltaTime);
    }

    /// <summary>A service updated after every <see cref="ITickService"/> each frame (cameras, followers).</summary>
    public interface ILateTickService
    {
        /// <summary>Lower runs first. Separate from <see cref="ITickService.TickPriority"/>, so one service can have both.</summary>
        int LateTickPriority { get; }

        void LateTick(float deltaTime);
    }
}
