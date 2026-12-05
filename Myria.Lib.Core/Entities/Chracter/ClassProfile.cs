using System.Text.Json;
using Myria.Lib.Core.Systems.Enums;

namespace Myria.Lib.Core.Entities.Characters
{
    public class ClassProfile
    {
        public string             Class       { get; set; } = "";
        /// <summary>
        /// Class group name, e.g. "Physical", "RangerRogue", "Mage", "DivineHybrid".
        /// Used for XP-transfer bonuses when switching within the same group.
        /// Mod-added classes may define any group string.
        /// </summary>
        public string             Group       { get; set; } = "Physical";
        public Dictionary<string, int> StatGrowth  { get; set; } = new();
        public int                HpPerLevel   { get; set; }
        public int                ManaPerLevel { get; set; }

        /// <summary>
        /// How far a character of this class can be from a target and still land a basic attack
        /// or a skill that doesn't specify its own <see cref="Skills.Skill.Range"/> — only
        /// meaningful to a real-time client with actual positions (see
        /// Myria.Mono.Screens.WorldScreen); turn-based clients ignore it entirely. Defaults to a
        /// melee-typical reach so classes/mods that don't set this explicitly behave exactly as
        /// they did before this field existed.
        /// </summary>
        public float AttackRange { get; set; } = 2.4f;

        /// <summary>
        /// Instinct passive, always active: the dodge chance a character of this class keeps even when an
        /// attacker's aim beats their evasion (where a hit would otherwise be guaranteed). Shrinks with
        /// evasion / aim, never reaches zero. 0 = no Instinct (most classes); the Rogue and Hunter have it
        /// so evasion stays a real defence for them against bosses. See CombatSystem.HitChance.
        /// </summary>
        public float InstinctDodge { get; set; }

        /// <summary>
        /// The class's bonuses to calculated stats (v0.3 class rework), keyed by <see cref="DerivedStat"/> id:
        /// <c>"modifiers": { "DEF": { "percent": 0.6 }, "BLOCK": { "flat": 0.1 } }</c>. This is where a
        /// class gets its identity (a Guardian's extreme DEF) instead of only from base stat growth.
        /// </summary>
        public Dictionary<string, ClassStatModifier> Modifiers { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Weapon kinds (<see cref="WeaponType"/>) this class may hold in the main hand, e.g.
        /// <c>["sword", "hammer"]</c>. With no MainHand and no OffHand list, weapons fall back to each
        /// item's AllowedClasses (mod classes, old data).
        /// </summary>
        public List<string> MainHand { get; set; } = new();

        /// <summary>
        /// Kinds this class may hold in the off hand: <c>["shield"]</c>, <c>["tome"]</c>, or a one-handed
        /// weapon kind for dual wielding (<c>["sword"]</c> - a Souls Knight wears a sword in each hand).
        /// </summary>
        public List<string> OffHand { get; set; } = new();

        /// <summary>Whether this class lists its weapons (then they decide, not AllowedClasses).</summary>
        public bool HasWeaponRules => MainHand.Count > 0 || OffHand.Count > 0;

        public bool AllowsMainHand(string? weaponType) =>
            weaponType != null && MainHand.Contains(weaponType, StringComparer.OrdinalIgnoreCase);

        public bool AllowsOffHand(string? weaponType) =>
            weaponType != null && OffHand.Contains(weaponType, StringComparer.OrdinalIgnoreCase);

        // ── Registry ─────────────────────────────────────────────────────────────

        private static Dictionary<string, ClassProfile> _all = new(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyDictionary<string, ClassProfile> All => _all;

        private static readonly JsonSerializerOptions _opts = new()
        {
            PropertyNameCaseInsensitive = true,
        };

        /// <summary>
        /// Loads class profiles from JSON. Replaces any previously loaded data.
        /// The JSON format is an array of ClassProfile objects, e.g.:
        /// [{ "class": "Archer", "group": "RangerRogue", "statGrowth": {...},
        ///    "hpPerLevel": 7, "manaPerLevel": 5 }]
        /// Mods can extend this file to add new moddable classes.
        /// </summary>
        public static void Load(string path = "Data/common/classes.json")
        {
            if (!File.Exists(path)) return;
            var profiles = JsonSerializer.Deserialize<List<ClassProfile>>(File.ReadAllText(path), _opts);
            if (profiles == null) return;
            Load(profiles);
        }

        /// <summary>Loads class profiles from already-parsed data (e.g. read from a database). Replaces any previously loaded data.</summary>
        public static void Load(List<ClassProfile> profiles)
        {
            foreach (var p in profiles)
                p.Modifiers = new Dictionary<string, ClassStatModifier>(p.Modifiers ?? new(), StringComparer.OrdinalIgnoreCase);

            _all = profiles
                .Where(p => !string.IsNullOrWhiteSpace(p.Class))
                .ToDictionary(p => p.Class, StringComparer.OrdinalIgnoreCase);
        }
    }
}
