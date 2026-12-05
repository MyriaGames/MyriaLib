namespace Myria.Lib.Core.Entities
{
    /// <summary>
    /// The ids of the calculated stats (v0.3 class rework). Each one is worked out the same way:
    /// <c>(value from the base stats + flat bonuses) × (1 + percent bonuses)</c>, and the class, gear
    /// and buffs can each add flat and percent bonuses to any of them (see
    /// <see cref="CombatEntity.GetStatModifier"/>). Level-ups still raise only STR/DEX/END/INT/SPR.
    /// </summary>
    public static class DerivedStat
    {
        /// <summary>Max health. Base: BaseHealth + class HP + END × 5, × the fight length multiplier.</summary>
        public const string HP = "HP";
        /// <summary>Max mana. Base: BaseMana + class MP + SPR × 5.</summary>
        public const string MP = "MP";
        /// <summary>Physical attack. Base: STR × 3.</summary>
        public const string ATK = "ATK";
        /// <summary>Physical defence. Base: END × 3.</summary>
        public const string DEF = "DEF";
        /// <summary>Magic attack. Base: INT × 3.</summary>
        public const string MATK = "MATK";
        /// <summary>Magic defence. Base: SPR × 3.</summary>
        public const string MDEF = "MDEF";
        /// <summary>Aim. Base: DEX.</summary>
        public const string AIM = "AIM";
        /// <summary>Evasion. Base: DEX × 0.85.</summary>
        public const string EVA = "EVA";
        /// <summary>Crit chance (fraction). Base: 10% + DEX/500, at most 30%; capped at 75% in total.</summary>
        public const string CRIT = "CRIT";
        /// <summary>Crit damage multiplier. Base: <see cref="Systems.CombatSystem.CritMultiplier"/>.</summary>
        public const string CRITDMG = "CRITDMG";
        /// <summary>Block chance (fraction). Base: none; capped at 75%.</summary>
        public const string BLOCK = "BLOCK";
        /// <summary>Share of dealt damage healed back (fraction). Base: none.</summary>
        public const string LIFESTEAL = "LIFESTEAL";
        /// <summary>Heal power: heals are multiplied by (1 + flat) × (1 + percent). Base: none.</summary>
        public const string HEAL = "HEAL";
        /// <summary>Extra damage when striking a target from behind (fraction; Mono only). Base: none.</summary>
        public const string BACKDMG = "BACKDMG";
        /// <summary>Extra crit chance when striking a target from behind (fraction; Mono only). Base: none.</summary>
        public const string BACKCRIT = "BACKCRIT";

        public static readonly IReadOnlyList<string> All = new[]
        {
            HP, MP, ATK, DEF, MATK, MDEF, AIM, EVA, CRIT, CRITDMG, BLOCK, LIFESTEAL, HEAL, BACKDMG, BACKCRIT,
        };

        /// <summary>The suffix that makes a buff's StatName a percent bonus ("DEF%" = +Magnitude × 100% DEF).</summary>
        public const string PercentSuffix = "%";
    }

    /// <summary>A flat and a percent bonus to one calculated stat (Percent 0.25 = +25%).</summary>
    public readonly record struct StatModifier(float Flat, float Percent)
    {
        public static readonly StatModifier Zero = new(0f, 0f);

        public static StatModifier operator +(StatModifier a, StatModifier b) =>
            new(a.Flat + b.Flat, a.Percent + b.Percent);

        /// <summary>(baseValue + Flat) × (1 + Percent), never below zero.</summary>
        public float Apply(float baseValue) => MathF.Max(0f, (baseValue + Flat) * (1f + Percent));

        /// <summary><see cref="Apply"/> rounded down to a whole number.</summary>
        public int ApplyInt(float baseValue) => (int)Apply(baseValue);
    }

    /// <summary>
    /// A class's bonus to one calculated stat, in classes.json:
    /// <c>"modifiers": { "DEF": { "percent": 0.6 }, "HP": { "flatPerLevel": 20 } }</c>.
    /// The per-level parts grow with the character's class level.
    /// </summary>
    public class ClassStatModifier
    {
        public float Flat { get; set; }
        public float FlatPerLevel { get; set; }
        public float Percent { get; set; }
        public float PercentPerLevel { get; set; }

        public StatModifier At(int classLevel) =>
            new(Flat + FlatPerLevel * classLevel, Percent + PercentPerLevel * classLevel);
    }
}
