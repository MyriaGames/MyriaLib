namespace Myria.Lib.Core.Entities.Items
{
    /// <summary>
    /// A gear set (v0.3, e.g. a dungeon's loot set): wearing several of its pieces gives skill
    /// bonuses - from two pieces on, and each further tier adds more (tiers stack). Keeps an older
    /// set useful at higher levels for its effect, not just its stats.
    /// </summary>
    public class ItemSet
    {
        public string Id { get; set; } = "";
        /// <summary>Localization key of the set's name.</summary>
        public string Name { get; set; } = "";
        public List<string> Items { get; set; } = new();
        public List<ItemSetTier> Tiers { get; set; } = new();
    }

    public class ItemSetTier
    {
        /// <summary>Equipped pieces of the set needed for this tier.</summary>
        public int Pieces { get; set; }
        public List<SkillSetBonus> Bonuses { get; set; } = new();
    }

    /// <summary>A bonus to one skill. Power and ManaCost are fractions of the skill's own values
    /// (0.10 = +10% power, -0.20 = 20% cheaper); Cooldown is in turns (-1 = one turn shorter).
    /// v0.3: a skill with effects gets <see cref="EffectPower"/> / <see cref="EffectDuration"/> instead
    /// of <see cref="Power"/> - the set strengthens what the skill does, not its damage.</summary>
    public class SkillSetBonus
    {
        public string SkillId { get; set; } = "";
        /// <summary>Damage (or healing) as a fraction: 0.15 = +15% of the skill's Damage/Heal. Effects stay.</summary>
        public float Power { get; set; }
        public float ManaCost { get; set; }
        public int Cooldown { get; set; }
        /// <summary>Strength of the skill's effects only (poison, regeneration, buffs, debuffs,
        /// lifesteal, lasting buffs) as a fraction: 0.4 = 40% stronger. Leaves its damage alone.</summary>
        public float EffectPower { get; set; }
        /// <summary>Turns added to each of the skill's effects (stun and silence, which have no strength).</summary>
        public int EffectDuration { get; set; }
        /// <summary>Real-clock minutes added to the skill's lasting buff.</summary>
        public int BuffMinutes { get; set; }
        /// <summary>Added to the skill's AggroModifier (group fights: aggro per use = 1 + AggroModifier).</summary>
        public float Aggro { get; set; }
    }
}
