namespace Hordebreak.Bootstrap
{
    /// <summary>
    /// The default start and update order of every service, in one place. Each service copies
    /// its default into an Inspector field, so a scene can override any of them without code.
    /// The bands below leave gaps of 10 or more: give each new service its own constant inside
    /// its band (for example <c>StartPlayer = 100</c>, <c>StartEnemies = 120</c>).
    /// </summary>
    public static class ServicePriorities
    {
        // ---- Start order (lower starts first) ----

        /// <summary>Core state first: the session, config, save data, rules.</summary>
        public const int StartCore = 0;

        /// <summary>The world: level bounds, obstacles and anything else read from the scene.</summary>
        public const int StartWorld = 50;

        /// <summary>Gameplay systems: player, enemies, spawners, projectiles, pickups.</summary>
        public const int StartGameplay = 100;

        /// <summary>Presentation last (camera, UI, audio): it only reads what the systems above set up.</summary>
        public const int StartPresentation = 200;

        // ---- Update order each frame (lower updates first) ----

        /// <summary>Input and session state (pause, phases) before anything moves.</summary>
        public const int TickCore = 0;

        /// <summary>Gameplay systems. Order them so readers update after the systems they read.</summary>
        public const int TickGameplay = 100;

        /// <summary>UI last, so it shows this frame's numbers.</summary>
        public const int TickPresentation = 200;

        // ---- Late update order (after every Tick) ----

        /// <summary>Cameras and followers, after everything has moved.</summary>
        public const int LateTickCamera = 0;
    }
}
