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
        /// <summary>The save file, right after the session: everything after it may read settings and unlocks.</summary>
        public const int StartSave = 5;
        /// <summary>The options (OptionsService): applied right after the save is read, before anything draws or plays.</summary>
        public const int StartOptions = 7;
        /// <summary>Sound: early, so every service can play through it from its first tick.</summary>
        public const int StartAudio = 10;

        /// <summary>The world: level bounds, obstacles and anything else read from the scene.</summary>
        public const int StartWorld = 50;

        /// <summary>The stage's light and air (StageService): before the map and the camera read the scene.</summary>
        public const int StartStage = 40;
        /// <summary>The stage's hazards (TerrainService): laid out before the decor keeps clear of its cliffs.</summary>
        public const int StartTerrain = 45;
        /// <summary>The run's weather (WeatherService): rolled after the stage and its hazards, before anything moves.</summary>
        public const int StartWeather = 47;

        /// <summary>The map's decor: laid out once from the run's MapConfig.</summary>
        public const int StartMap = 50;

        /// <summary>Gameplay systems: player, enemies, spawners, projectiles, pickups.</summary>
        public const int StartGameplay = 100;

        public const int StartPlayer = 100;
        public const int StartPickups = 105;
        public const int StartEnemies = 110;
        public const int StartSpawner = 120;
        public const int StartProjectiles = 130;
        public const int StartZones = 135;
        /// <summary>After projectiles: the starting weapon is equipped here and needs the projectile pools.</summary>
        public const int StartWeapons = 140;
        public const int StartProgression = 150;
        /// <summary>Enemy shots, ground warnings, bosses and chests: after the enemies, weapons and build they serve.</summary>
        public const int StartHostileShots = 112;
        public const int StartTelegraphs = 114;
        public const int StartBosses = 125;
        public const int StartChests = 155;
        /// <summary>The Break meter (BreakService): after the enemies, player, camera and sounds it drives.</summary>
        public const int StartBreak = 157;

        /// <summary>Graveyard keepers (KeeperService): after the services its curses and rewards reach (Break, chests, spawner).</summary>
        public const int StartKeepers = 158;
        /// <summary>Breakable lanterns (LanternService): after the enemies they are, the pickups they pull and the player.</summary>
        public const int StartLanterns = 154;
        /// <summary>The Sexton (SextonService): after the player it hunts.</summary>
        public const int StartSexton = 159;
        /// <summary>The lobby's gates (LobbyService), after the player it watches.</summary>
        public const int StartLobby = 160;
        /// <summary>The run log (RunLogService): after every service whose events it records.</summary>
        public const int StartRunLog = 165;

        /// <summary>Presentation last (camera, UI, audio): it only reads what the systems above set up.</summary>
        public const int StartPresentation = 200;

        public const int StartCamera = 200;
        /// <summary>After the camera: effects hook its shake.</summary>
        public const int StartVfx = 205;
        /// <summary>The ground's effects (TerrainFxService): after the effects, which it plays through.</summary>
        public const int StartTerrainFx = 206;
        public const int StartHud = 210;
        public const int StartLobbyView = 210;

        // ---- Update order each frame (lower updates first) ----

        /// <summary>Input and session state (pause, phases, run clock) before anything moves.</summary>
        public const int TickCore = 0;
        /// <summary>After the session: leaving a finished run for the lobby.</summary>
        public const int TickStage = 5;
        /// <summary>After the session's clock: the weather's speeds, wind and sight are set before anything reads them.</summary>
        public const int TickWeather = 6;

        /// <summary>Gameplay systems. Order them so readers update after the systems they read.</summary>
        public const int TickGameplay = 100;

        /// <summary>The player moves first, so everything this frame reads its new position.</summary>
        public const int TickPlayer = 100;
        /// <summary>After the player moves: the horde's path round cliffs follows its new position this frame.</summary>
        public const int TickTerrain = 105;
        /// <summary>Spawns before enemies move, so new enemies join this frame's grid.</summary>
        public const int TickSpawner = 110;
        /// <summary>Enemies move, hurt the player and rebuild their spatial grid.</summary>
        public const int TickEnemies = 120;
        /// <summary>Weapons aim with the grid the enemies just rebuilt.</summary>
        public const int TickWeapons = 130;
        public const int TickProjectiles = 140;
        public const int TickZones = 145;
        public const int TickPickups = 150;
        /// <summary>Level-ups open after this frame's XP is collected.</summary>
        public const int TickProgression = 160;
        /// <summary>Bosses decide before the horde moves, so a dash or a stand-still applies this frame.</summary>
        public const int TickBosses = 115;
        /// <summary>Enemy shots fly and ground warnings count down after the horde has moved.</summary>
        public const int TickHostileShots = 142;
        public const int TickTelegraphs = 147;
        /// <summary>Chests open after this frame's pickups, before level-ups.</summary>
        public const int TickChests = 155;
        /// <summary>The Break meter: after this frame's kills (weapons, projectiles, zones, warnings), before pickups.</summary>
        public const int TickBreak = 148;

        /// <summary>Graveyard keepers: after this frame's movement and kills, before pickups (Dim lantern) and chests (its pay).</summary>
        public const int TickKeepers = 149;
        /// <summary>Lanterns and their drops: after this frame's kills and the gems' pull, before chests.</summary>
        public const int TickLanterns = 152;
        /// <summary>The Sexton: after the player and the horde have moved this frame.</summary>
        public const int TickSexton = 125;
        /// <summary>The lobby's gates, after the player has moved this frame.</summary>
        public const int TickLobby = 170;
        /// <summary>The run log's crowd count: after this frame's spawns and kills.</summary>
        public const int TickRunLog = 175;

        /// <summary>UI last, so it shows this frame's numbers.</summary>
        public const int TickPresentation = 200;

        /// <summary>Effects age and draw after this frame's hits, kills and pickups have raised their events.</summary>
        /// <summary>The ground's effects (TerrainFxService): queued before the effects tick draws them.</summary>
        public const int TickTerrainFx = 188;
        public const int TickVfx = 190;
        public const int TickMap = 195;
        public const int TickHud = 200;
        /// <summary>Music follows the run clock.</summary>
        public const int TickAudio = 198;
        public const int TickLobbyView = 200;

        // ---- Late update order (after every Tick) ----

        /// <summary>Cameras and followers, after everything has moved.</summary>
        public const int LateTickCamera = 0;
    }
}
