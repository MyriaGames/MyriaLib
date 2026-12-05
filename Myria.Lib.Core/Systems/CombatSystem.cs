using Myria.Lib.Core.Entities.Monsters;
using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Skills;
using Myria.Lib.Core.Systems.Interfaces;
namespace Myria.Lib.Core.Systems
{
    public static class CombatSystem
    {
        private class PendingAction
        {
            public int TurnsRemaining { get; set; }
            public Action Execute { get; set; }
        }

        private static readonly Random _random = Random.Shared;
        public static bool TryHit(ICombatant attacker, ICombatant defender) => TryHit(attacker, defender, _random);

        /// <summary><see cref="TryHit(ICombatant, ICombatant)"/> with the caller's Random (Mono's seeded,
        /// reproducible realm).</summary>
        public static bool TryHit(ICombatant attacker, ICombatant defender, Random rng)
        {
            float hitChance = HitChance(attacker.TotalAim, defender.TotalEvasion, defender.InstinctDodge);
            if (hitChance >= 1f) return true;   // guaranteed hit
            return (float)rng.NextDouble() <= hitChance;
        }

        /// <summary>
        /// Chance that an attack with <paramref name="aim"/> hits a defender with <paramref name="evasion"/>.
        /// The same rule for players and monsters: aim at or above evasion always hits, below it the
        /// chance is aim / evasion. A defender with an Instinct passive (<see cref="ICombatant.InstinctDodge"/>,
        /// the Rogue and the Hunter) always keeps some dodge chance on top: instinct × evasion / aim,
        /// never more than the instinct itself - so it shrinks against very accurate attackers but never
        /// reaches zero, and it joins the normal rule without a jump at aim = evasion.
        /// </summary>
        public static float HitChance(float aim, float evasion, float instinct = 0f)
        {
            float hit = aim >= evasion ? 1f : aim / evasion;
            if (instinct > 0f)
            {
                float dodge = instinct * (aim <= 0f ? 1f : MathF.Min(1f, evasion / aim));
                hit = MathF.Min(hit, 1f - dodge);
            }
            return Math.Clamp(hit, 0f, 1f);
        }
        // ── One damage rule for attacks and skills (v0.3 revamp, user decision 2026-11-29) ──────
        //
        // damage = raw × K / (K + DEF), K = the attacker's own attack value (ATK, or MATK for magic),
        // so only the ratio of attack to defense matters: DEF equal to the attack halves a hit, and no
        // DEF ever reaches zero. raw = attack + the strike's own damage: a normal attack adds half its
        // weapon's attack (1 without a weapon), a skill adds its Damage. Attacks and skills alike can
        // miss, be blocked (half damage) and - from players - crit.

        /// <summary>Crit chance of a player strike: 10% + DEX/500 (at most 30%) plus the crit bonuses from
        /// class, gear and buffs (<see cref="Entities.CombatEntity.CritChance"/>).</summary>
        public static float CritChance(ICombatant attacker) =>
            attacker is Entities.CombatEntity e ? e.CritChance : Math.Min(0.30f, 0.10f + attacker.TotalDEX / 500f);

        /// <summary>What a crit of <paramref name="attacker"/> multiplies damage by: <see cref="CritMultiplier"/>
        /// plus its crit damage bonuses.</summary>
        public static float CritDamageMultiplier(ICombatant attacker) =>
            attacker is Entities.CombatEntity e ? e.CritDamageMultiplier : CritMultiplier;

        /// <summary>Damage multiplier of a critical hit.</summary>
        public static float CritMultiplier { get; set; } = 1.75f;

        /// <summary>raw × K / (K + DEF), K = the attack value; 0 when there is no attack.</summary>
        public static float Mitigate(float raw, float attack, float defense)
        {
            if (raw <= 0f || attack <= 0f) return 0f;
            return raw * attack / (attack + Math.Max(0f, defense));
        }

        /// <summary>What a normal attack adds on top of the attack value: half the weapon's ATK (or
        /// MATK), 1 without a weapon (monsters, bare hands).</summary>
        public static float WeaponStrikeBonus(ICombatant attacker, bool magic)
        {
            if (attacker is Entities.CombatEntity { WeaponSlot: { } weapon } entity && entity.ActiveGear.Contains(weapon))
                return Math.Max(1f, (magic ? weapon.Bonuses.MATK : weapon.Bonuses.ATK) / 2f);
            return 1f;
        }

        /// <summary>A normal attack before the hit/block/crit rolls: the physical (ATK vs DEF) or the
        /// magic (MATK vs MDEF) strike, whichever is stronger.</summary>
        public static float NormalAttackDamage(ICombatant attacker, ICombatant defender)
        {
            float atk = attacker.TotalPhysicalAttack, matk = attacker.TotalMagicAttack;
            float pdmg = Mitigate(atk + WeaponStrikeBonus(attacker, false), atk, defender.TotalPhysicalDefense);
            float mdmg = Mitigate(matk + WeaponStrikeBonus(attacker, true), matk, defender.TotalMagicDefense);
            return Math.Max(pdmg, mdmg);
        }

        /// <summary>The rolls every strike goes through: hit (0 = miss), block (half), crit (players
        /// only, x<see cref="CritMultiplier"/>), a monster's DamageScale, at least 1 on a hit.</summary>
        public static (int Damage, bool IsCritical) Roll(float damage, ICombatant attacker, ICombatant defender, bool canCrit, Random rng)
        {
            if (!TryHit(attacker, defender, rng)) return (0, false);
            if ((float)rng.NextDouble() < defender.GetBlockChance())
                damage /= 2;
            bool isCrit = canCrit && (float)rng.NextDouble() < CritChance(attacker);
            if (isCrit) damage *= CritDamageMultiplier(attacker);
            if (attacker is Myria.Lib.Core.Entities.Monsters.Monster { DamageScale: not 1f } scaled)
                damage *= scaled.DamageScale;
            return (Math.Max(1, (int)damage), isCrit);
        }

        public static int CalculateDamage(ICombatant attacker, ICombatant defender) => CalculateDamage(attacker, defender, _random);

        /// <summary>Basic attack damage without crits (monsters; 0 = miss) with the caller's Random.</summary>
        public static int CalculateDamage(ICombatant attacker, ICombatant defender, Random rng) =>
            Roll(NormalAttackDamage(attacker, defender), attacker, defender, false, rng).Damage;

        /// <summary>Basic attack damage with crits (players; 0 = miss).</summary>
        public static (int Damage, bool IsCritical) CalculateDamageWithCrit(ICombatant attacker, ICombatant defender) =>
            CalculateDamageWithCrit(attacker, defender, _random);

        /// <summary>Basic attack damage with crits (0 = miss) with the caller's Random.</summary>
        public static (int Damage, bool IsCritical) CalculateDamageWithCrit(ICombatant attacker, ICombatant defender, Random rng) =>
            Roll(NormalAttackDamage(attacker, defender), attacker, defender, true, rng);


        // ── Skill rules (shared by solo, group and PvP fights and Mono) ─────────

        /// <summary>The attack value a skill strikes (or heals) with: ATK, MATK, DexterityAttack, ... (STR/INT
        /// skills like ATK/MATK skills). It is both the attack part of the raw damage and K.</summary>
        public static int SkillBaseStat(Character caster, Skill skill) =>
            skill.StatToScaleFrom.ToUpperInvariant() switch
            {
                "ATK"  => caster.TotalPhysicalAttack,
                "MATK" => caster.TotalMagicAttack,
                "SPR"  => caster.SpiritPower,
                "INT"  => caster.TotalMagicAttack,
                "DEX"  => caster.DexterityAttack,
                "AIM"  => caster.TotalAim * 2,
                "EVA"  => caster.TotalEvasion * 2,
                "END"  => caster.TotalEND,
                "STR"  => caster.TotalPhysicalAttack,
                _      => caster.TotalPhysicalAttack
            };

        /// <summary>A skill's damage before the rolls (0 for healing skills): raw = attack value + the
        /// skill's Damage, against DEF (physical) or MDEF (magic). A skill with less Damage than half
        /// the weapon's attack hits softer than a normal attack.</summary>
        public static float SkillDamageBeforeRolls(Character caster, Skill skill, ICombatant target)
        {
            if (skill.IsHealing) return 0f;
            float attack = SkillBaseStat(caster, skill);
            float def = skill.Type == SkillType.Physical ? target.TotalPhysicalDefense : target.TotalMagicDefense;
            return Mitigate(attack + skill.Damage, attack, def);
        }

        /// <summary>A skill strike on <paramref name="target"/> (computed, not applied): it can miss
        /// (0), be blocked and crit, like a normal attack.</summary>
        public static (int Damage, bool IsCritical) SkillStrike(Character caster, Skill skill, ICombatant target, Random? rng = null)
        {
            if (skill.IsHealing) return (0, false);
            return Roll(SkillDamageBeforeRolls(caster, skill, target), caster, target, true, rng ?? _random);
        }

        /// <summary>A skill's damage without the rolls (previews, AI): at least 1, 0 for healing skills.</summary>
        public static int SkillDamage(Character caster, Skill skill, ICombatant target) =>
            skill.IsHealing ? 0 : Math.Max(1, (int)SkillDamageBeforeRolls(caster, skill, target));

        /// <summary>Most the caster's stats can add to a heal (fraction): approached, never reached.</summary>
        public const float HealStatShare = 0.10f;

        /// <summary>A healing skill's direct heal (computed, not applied): the skill's Heal is the heal,
        /// the healer's stat S adds up to 10% of it - Heal × (1 + 10% × S / (S + Heal)), so a stat as big
        /// as the heal adds 5% - through <see cref="Entities.CombatEntity.ScaleHeal"/>. 0 for other skills.</summary>
        public static int SkillHeal(Character caster, Skill skill)
        {
            if (!skill.IsHealing || skill.Heal <= 0f) return 0;
            float s = Math.Max(0, SkillBaseStat(caster, skill));
            float heal = skill.Heal * (1f + HealStatShare * s / (s + skill.Heal)) * caster.HealPowerMultiplier;
            return Entities.CombatEntity.ScaleHeal((int)heal);   // rounded down: the stats never reach the full 10%
        }
    }

}