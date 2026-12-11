namespace Hordebreak.Core
{
    /// <summary>
    /// The run's weather (GDD: "Weather system"). Each stage run rolls one of the five; <see cref="None"/> is the lobby
    /// and any run without a weather config.
    /// </summary>
    public enum WeatherKind
    {
        None,
        /// <summary>Short sight around the hero; enemies a little slower.</summary>
        Fog,
        /// <summary>Everyone slower; Lightning weapons fire more often, Fire weapons hit softer.</summary>
        Rain,
        /// <summary>Shots pushed along one direction; the hero and the horde drift with it.</summary>
        Wind,
        /// <summary>Embers fall on marked spots near the hero and burn whoever stands there.</summary>
        AshStorm,
        /// <summary>Everyone slower, a white-out on sight, and ice grips even less.</summary>
        Blizzard
    }

    /// <summary>Where the run's weather stands at one moment of the clock.</summary>
    public enum WeatherPhase
    {
        /// <summary>No event and none due within the warning time.</summary>
        Clear,
        /// <summary>The next event is due within the warning time: sky, HUD and sound give notice.</summary>
        Warning,
        /// <summary>An event is blowing (its intensity ramps in and out).</summary>
        Active
    }
}
