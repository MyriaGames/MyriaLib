namespace Myria.Lib.Core.Systems.Enums
{
    /// <summary>
    /// Built-in character class identifiers. Stored and compared as strings so that
    /// mod-added classes (defined in Data/common/classes.json) work the same way as
    /// these built-ins without requiring any code changes.
    /// </summary>
    public static class CharacterClass
    {
        // v0.3 class rework (2026-12-05): 13 classes.
        public const string Guardian      = "Guardian";
        public const string SoulsKnight   = "SoulsKnight";
        public const string Fighter       = "Fighter";
        public const string EarthMage     = "EarthMage";
        public const string Rogue         = "Rogue";
        public const string Hunter        = "Hunter";
        public const string Archer        = "Archer";
        public const string Barbarian     = "Barbarian";
        public const string FireMage      = "FireMage";
        public const string IceMage       = "IceMage";
        public const string Cleric        = "Cleric";
        public const string Druid         = "Druid";
        public const string NatureMage    = "NatureMage";

        // Retired by the rework. Knight was renamed to Guardian (ClassMigration renames it on load);
        // characters of the three old mages pick a new class. Kept for old saves and legacy ints.
        public const string Knight        = "Knight";
        public const string ElementalMage = "ElementalMage";
        public const string ArcanMage     = "ArcanMage";
        public const string RunicMage     = "RunicMage";

        /// <summary>All built-in class IDs. Mod-added classes appear in ClassProfile.All.Keys.</summary>
        public static readonly IReadOnlyList<string> AllBuiltIn = new[]
        {
            Guardian, SoulsKnight, Fighter, EarthMage, Rogue, Hunter, Archer,
            Barbarian, FireMage, IceMage, Cleric, Druid, NatureMage,
        };

        /// <summary>Old class ids that now go by another name (old -> new).</summary>
        public static readonly IReadOnlyDictionary<string, string> Renamed =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [Knight] = Guardian };

        /// <summary>Classes removed by the rework: their characters choose a new class.</summary>
        public static readonly IReadOnlyList<string> Removed = new[] { ElementalMage, ArcanMage, RunicMage };


        /// <summary>Maps the old enum integer values to string IDs (for save-file migration).</summary>
        public static readonly IReadOnlyDictionary<int, string> FromLegacyInt =
            new Dictionary<int, string>
            {
                [0]  = Archer,
                [1]  = Hunter,
                [2]  = Knight,
                [3]  = Fighter,
                [4]  = Barbarian,
                [5]  = Cleric,
                [6]  = Rogue,
                [7]  = ElementalMage,
                [8]  = ArcanMage,
                [9]  = Druid,
                [10] = SoulsKnight,
                [11] = RunicMage,
            };
    }
}
