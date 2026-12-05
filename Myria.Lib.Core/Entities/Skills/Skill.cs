using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Effects;
using Myria.Lib.Core.Systems.Enums;
using Myria.Lib.Core.Systems.Interfaces;
using System.Text.Json.Serialization;

namespace Myria.Lib.Core.Entities.Skills
{
    public enum SkillType { Physical, Magical }

    public class Skill
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public int CastTime { get; set; } = 0;     // turns before it activates
        public int RecoveryTime { get; set; } = 0; // turns before you can act again (universal, any skill)
        // Turns before THIS specific skill can be used again, independent of RecoveryTime - 0 means
        // no cooldown (usable every time RecoveryTime allows an action, same as before this existed).
        public int Cooldown { get; set; } = 0;
        [JsonConverter(typeof(CharacterClassJsonConverter))]
        public string Class { get; set; } = "";
        public bool IsHealing { get; set; } = false;
        public int ManaCost { get; set; }
        public SkillType Type { get; set; }
        [JsonConverter(typeof(SkillTargetJsonConverter))]
        public string Target { get; set; }

        /// <summary>Damage the skill adds to the caster's attack value (raw = attack + Damage, see
        /// CombatSystem.SkillDamageBeforeRolls). The authored value is the one at skill level 1; the
        /// effective skill carries it grown by skill level, power upgrades and gear sets.</summary>
        public float Damage { get; set; }

        /// <summary>A healing skill's heal (the caster's stats add at most 10%, see CombatSystem.SkillHeal).
        /// Authored at skill level 1, grown like <see cref="Damage"/> on the effective skill.</summary>
        public float Heal { get; set; }

        /// <summary>The attack value the skill strikes or heals with (ATK, MATK, DEX, SPR, ...).</summary>
        public string StatToScaleFrom { get; set; } = "ATK";

        /// <summary>Multiplier on the fixed magnitudes of this skill's flat effects (poison, regeneration,
        /// stat buffs): skill level growth x power upgrades x gear-set effect power. 1 on templates.</summary>
        public float EffectScale { get; set; } = 1f;

        /// <summary>Multiplier on percentage effects (lifesteal, mana siphon, resurrection, aggro) and the
        /// lasting buff: power upgrades x gear-set effect power - skill levels don't grow percentages.</summary>
        public float PercentEffectScale { get; set; } = 1f;

        public int MinLevel { get; set; } = 1;

        /// <summary>
        /// Which clients have this skill (v0.3 class rework): null = all, <see cref="Services.Builder.SkillFactory.Classic"/>
        /// (Wpf/Console, turn-based) or <see cref="Services.Builder.SkillFactory.Mono"/> (real-time, e.g. the Hunter's traps).
        /// </summary>
        public string? Platform { get; set; }

        /// <summary>
        /// How far the caster can be from the target and still activate this skill, in the same
        /// world units a real-time client's positions use (turn-based clients ignore this
        /// entirely — see Myria.Mono.Screens.WorldScreen). 0 (the default) means "use the
        /// caster's class-level default reach" rather than a literal zero range, so existing
        /// skill data needs no changes: only skills meant to reach further (or less far) than
        /// their class's usual attack range need an explicit value here.
        /// </summary>
        public float Range { get; set; } = 0f;

        // Extra aggro generated when this skill is cast, on top of the base +1.
        // Default 0 means the skill generates the standard 1.0 aggro.
        public float AggroModifier { get; set; } = 0f;

        // Data-driven effects applied when the skill fires.
        // Each entry references an EffectDefinition by ID and specifies who receives it.
        public List<SkillEffectEntry> Effects { get; set; } = new();

        // Optional code-defined effect hook for special cases not covered by EffectDefinition.
        [JsonIgnore]
        public Action<Character, ICombatant>? Effect { get; set; }

        /// <summary>Purchasable upgrades for this specific skill, bought with points earned by
        /// leveling it up through use - see SkillProgress/SkillLevelingService. Empty by default;
        /// authoring these per skill is content work, not required for the leveling mechanism to
        /// function (a skill with no upgrade options still levels up and gets its automatic
        /// baseline growth, it just has nothing to spend points on yet).</summary>
        public List<SkillUpgradeOption> UpgradeOptions { get; set; } = new();

        /// <summary>Optional lasting buff (max HP/MP for real-clock minutes, across fights) - see
        /// <see cref="LastingBuffDefinition"/>. Null for every skill without one.</summary>
        public LastingBuffDefinition? LastingBuff { get; set; }

        /// <summary>Extra strength of this skill's effects (fraction, from gear sets) - already folded into
        /// <see cref="EffectScale"/>, <see cref="PercentEffectScale"/> and <see cref="LastingBuff"/>; kept for display.</summary>
        public float EffectPowerBonus { get; set; }

        /// <summary>Turns added to each effect this skill applies (from gear sets).</summary>
        public int EffectDurationBonus { get; set; }

        /// <summary>Returns a copy of this Skill with the given deltas applied - used by
        /// SkillLevelingService to build a character-specific effective Skill instance without
        /// mutating the shared template every character of this class points to.</summary>
        /// <param name="powerMultiplier">On Damage and Heal (skill level x upgrades x set Power).</param>
        /// <param name="effectMultiplier">On flat effect magnitudes (skill level x upgrades x set effect power).</param>
        /// <param name="percentMultiplier">On percentage effects and the lasting buff (upgrades x set effect power).</param>
        public Skill CloneWithDeltas(float powerMultiplier, float effectMultiplier, float percentMultiplier,
            int manaCostDelta, int cooldownDelta, int castTimeDelta, int recoveryTimeDelta,
            IEnumerable<SkillEffectEntry> addedEffects, float effectPowerDelta = 0f, int effectDurationDelta = 0,
            int buffMinutesDelta = 0, float aggroDelta = 0f)
        {
            var lasting = LastingBuff;
            if (lasting != null && (percentMultiplier != 1f || buffMinutesDelta != 0))
                lasting = new LastingBuffDefinition
                {
                    HpPercent = lasting.HpPercent * percentMultiplier,
                    MpPercent = lasting.MpPercent * percentMultiplier,
                    DurationMinutes = Math.Max(1, lasting.DurationMinutes + buffMinutesDelta),
                };
            var clone = new Skill
            {
                Id = Id,
                Name = Name,
                Description = Description,
                CastTime = Math.Max(0, CastTime + castTimeDelta),
                RecoveryTime = Math.Max(0, RecoveryTime + recoveryTimeDelta),
                Cooldown = Math.Max(0, Cooldown + cooldownDelta),
                Class = Class,
                IsHealing = IsHealing,
                ManaCost = Math.Max(0, ManaCost + manaCostDelta),
                Type = Type,
                Target = Target,
                Damage = Damage * powerMultiplier,
                Heal = Heal * powerMultiplier,
                StatToScaleFrom = StatToScaleFrom,
                EffectScale = EffectScale * effectMultiplier,
                PercentEffectScale = PercentEffectScale * percentMultiplier,
                MinLevel = MinLevel,
                Platform = Platform,
                Range = Range,
                AggroModifier = AggroModifier + aggroDelta,
                Effects = new List<SkillEffectEntry>(Effects),
                Effect = Effect,
                UpgradeOptions = UpgradeOptions,
                LastingBuff = lasting,
                EffectPowerBonus = EffectPowerBonus + effectPowerDelta,
                EffectDurationBonus = EffectDurationBonus + effectDurationDelta,
            };
            clone.Effects.AddRange(addedEffects);
            return clone;
        }
    }

}
