namespace Myria.Lib.Core.Services
{
    /// <summary>
    /// The level cap (v0.3): the highest level a character, a class and every profession aspect can
    /// reach. Raise it here (or through <c>GameConfig.SetLevelCap</c>) when the world grows past the
    /// current rooms; nothing else needs to change. XP earned at the cap is not kept - a character at
    /// the cap stays at 0 XP, and a profession aspect stops at the XP that reaches the cap.
    /// <para>
    /// Profession thresholds above the cap (upgrade gates, gather bonuses, the top of the craft-quality
    /// curve) stay as they are, so they simply unlock when the cap is raised.
    /// </para>
    /// </summary>
    public static class LevelCap
    {
        public static int Max { get; set; } = 50;
    }
}
