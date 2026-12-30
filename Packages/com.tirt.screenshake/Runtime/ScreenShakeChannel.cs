namespace Tirt.ScreenShake
{
    /// <summary>
    /// Semantic channel for a camera-shake request. <see cref="ScreenShakeMixer"/> applies channel gain, ducking,
    /// overlap merging, and limiting rules based on the channel.
    /// </summary>
    public enum ScreenShakeChannel : byte
    {
        /// <summary>Hits a local player deals or takes. Always plays at full strength and ducks non-local channels.</summary>
        LocalCombat,

        /// <summary>Hits involving non-local actors (remote players, bots, AI). Scales down by 1/sqrt(n).</summary>
        OtherCombat,

        /// <summary>World events and environmental hazards. Overlapping impulses merge into a single rumble.</summary>
        World,

        /// <summary>Menus, countdowns, transitions, and cinematics. Overlapping impulses merge cleanly.</summary>
        Presentation,
    }
}
