using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Effects;
using Myria.Lib.Core.Entities.Skills;

namespace Myria.Lib.Core.Services
{
    /// <summary>
    /// Per-skill usage-based leveling, replacing the old skill-combination systems. Mirrors
    /// Character.Stats.UnusedPoints/LevelUp/RecalculateUnusedPoints exactly, once per skill instead
    /// of once per character: using a skill grants it usage toward a level; leveling up grants an
    /// automatic baseline power increase (no choice) plus unspent points; points are spent on
    /// skill-specific upgrades (Skill.UpgradeOptions), never combined into a new skill.
    /// </summary>
    public static class SkillLevelingService
    {
        // Usage-count thresholds per skill level (v0.3, 2026-11-29: shortened so skills keep pace with
        // their character). Level L needs about 5 + 1.25 x L x (L-1) uses: a character needs ~4L kills per
        // level (50 L^2 XP at ~12L XP a kill) and a skill used in rotation gets ~0.7 uses a kill, so a
        // regularly used skill reaches the character's level with room to spare (~3,100 uses for 50 of
        // the ~3,600 a skill gets on the way). A skill never levels past its character (EffectiveLevelCap).
        // Settable so a mod or a rebalance pass can replace the curve without a recompile.
        public static (int Uses, int Level)[] LevelBreakpoints { get; set; } =
        {
            (10, 2), (15, 3), (20, 4), (30, 5), (45, 6), (60, 7), (75, 8), (95, 9), (120, 10), (145, 11),
            (170, 12), (200, 13), (235, 14), (270, 15), (305, 16), (345, 17), (390, 18), (435, 19), (480, 20), (530, 21),
            (585, 22), (640, 23), (695, 24), (755, 25), (820, 26), (885, 27), (950, 28), (1020, 29), (1095, 30), (1170, 31),
            (1245, 32), (1325, 33), (1410, 34), (1495, 35), (1580, 36), (1670, 37), (1765, 38), (1860, 39), (1955, 40), (2055, 41),
            (2160, 42), (2265, 43), (2370, 44), (2480, 45), (2595, 46), (2710, 47), (2825, 48), (2945, 49), (3070, 50)
        };

        /// <summary>Highest skill level (the character level cap).</summary>
        public const int MaxSkillLevel = 50;

        /// <summary>
        /// Power growth per skill level (v0.3 revamp, user decision 2026-11-29): every level multiplies a
        /// skill's Damage, Heal and flat effect values by (1 + this), compounding - level 1 is the
        /// authored value. 0.14 keeps pace with gear, which grows ~250x from level 10 to 50 (placeholder).
        /// </summary>
        public static float PowerGrowthPerLevel { get; set; } = 0.14f;

        /// <summary>The multiplier skill level <paramref name="level"/> gives Damage, Heal and flat effects.</summary>
        public static float LevelPower(int level) => MathF.Pow(1f + PowerGrowthPerLevel, Math.Max(0, level - 1));

        // Points granted per level gained (spent on upgrades: small power percentages, mana, cooldown,
        // aggro, added effects). Placeholder, balance work.
        public const int PointsPerLevel = 1;

        // Flat cost to respec one skill's purchased upgrades, in BRONZE (what MoneyBag.TrySpend takes).
        // 100 silver: meant to hurt but stay reachable (kills drop 25-75 bronze) - placeholder, balance work.
        public static long RespecCostBronze => 100 * Money.BRONZE_PER_SILVER;

        // ── Cost fade ───────────────────────────────────────────────────────────────────────────
        // A skill's authored ManaCost/Cooldown are its TARGET values: an unleveled skill is pricier and
        // slower to reuse, fading linearly to the authored numbers by NerfFadeReferenceLevel. (Its power
        // no longer fades: Damage/Heal are authored at level 1 and grow with every level, see
        // PowerGrowthPerLevel.) Placeholders pending balance tuning.
        public const int NerfFadeReferenceLevel = 5;
        public const float BaseManaCostSurchargeFraction = 0.5f;   // e.g. 0.5 = 50% pricier than target at level 1
        public const int BaseCooldownBonusTurns = 2;                // extra cooldown turns added at level 1

        public static SkillProgress GetOrCreate(Character character, string skillId)
        {
            var progress = character.SkillProgress.FirstOrDefault(p => p.SkillId == skillId);
            if (progress == null)
            {
                progress = new SkillProgress { SkillId = skillId, Level = MinLevelOf(skillId) };
                character.SkillProgress.Add(progress);
            }
            return progress;
        }

        /// <summary>
        /// The level <paramref name="usageCount"/> uses give a skill unlocked at character level
        /// <paramref name="minLevel"/> (v0.3, 2026-11-29): it starts at its unlock level and climbs the curve
        /// from there - a skill learnt at 25 is level 25 at once and its next levels come quickly, so a
        /// late skill isn't stuck far below its character. Skills from level 1 work as before.
        /// </summary>
        public static int ResolveLevel(int usageCount, int minLevel) =>
            Math.Max(1, minLevel) - 1 + ResolveLevel(usageCount);

        /// <summary>The skill's unlock level (1 when unknown).</summary>
        public static int MinLevelOf(string skillId) =>
            Math.Max(1, Myria.Lib.Core.Services.Builder.SkillFactory.GetSkill(skillId)?.MinLevel ?? 1);

        public static int ResolveLevel(int usageCount)
        {
            int level = 1;
            foreach (var (uses, lvl) in LevelBreakpoints)
                if (usageCount >= uses) level = lvl;
            return level;
        }

        /// <summary>
        /// Anti-tamper recompute: Level and UnspentPoints are always derived fresh from UsageCount
        /// and PurchasedUpgradeIds, never trusted from a client directly - mirrors
        /// Character.RecalculateUnusedPoints. Call after GrantUsage, and on every character load.
        /// </summary>
        public static void RecalculateLevelAndPoints(Character character, string skillId)
        {
            var progress = GetOrCreate(character, skillId);
            int minLevel = MinLevelOf(skillId);
            progress.Level = Math.Min(ResolveLevel(progress.UsageCount, minLevel), EffectiveLevelCap(character));
            // points for the levels gained since the unlock (a late skill doesn't start with a pile of them)
            int earned = Math.Max(0, (progress.Level - minLevel) * PointsPerLevel);
            progress.UnspentPoints = Math.Max(0, earned - progress.PurchasedUpgradeIds.Count);
        }

        /// <summary>A skill can't level past its character, nor past <see cref="MaxSkillLevel"/>.</summary>
        public static int EffectiveLevelCap(Character character) => Math.Clamp(character.Level, 1, MaxSkillLevel);

        /// <summary>Call exactly once per successful cast of this skill in combat (not on mere
        /// lookup/resolution - see ResolveEffectiveSkill, which is side-effect-free).</summary>
        public static void GrantUsage(Character character, string skillId)
        {
            var progress = GetOrCreate(character, skillId);
            progress.UsageCount++;
            RecalculateLevelAndPoints(character, skillId);
        }

        /// <summary>Resolves how many times a given upgrade option can be purchased in total - see
        /// SkillUpgradeOption.MaxPurchases for the inference rule. 0 means unlimited (repeatable
        /// indefinitely). Shared by TrySpendPoint (server-authoritative) and any UI that wants to
        /// show purchase state without duplicating the inference rule.</summary>
        public static int GetEffectiveMaxPurchases(SkillUpgradeOption option) =>
            option.MaxPurchases > 0 ? option.MaxPurchases : (option.AddedEffects.Count > 0 ? 1 : 0);

        /// <summary>Spends one of this skill's unspent points on one of its own upgrade options.
        /// Upgrades can be purchased more than once (stacking their deltas again each time) up to
        /// GetEffectiveMaxPurchases, and only once the skill has reached the upgrade's RequiredLevel.
        /// Returns false (with a reason code in <paramref name="error"/>) if the upgrade doesn't
        /// exist on this skill, the skill isn't leveled enough yet, it's already at its purchase
        /// cap, or there's no unspent point to spend.</summary>
        public static bool TrySpendPoint(Character character, Skill baseSkill, string upgradeId, out string error)
        {
            RecalculateLevelAndPoints(character, baseSkill.Id); // re-derive before trusting UnspentPoints
            var progress = GetOrCreate(character, baseSkill.Id);

            var upgrade = baseSkill.UpgradeOptions.FirstOrDefault(u => u.Id == upgradeId);
            if (upgrade == null)
            {
                error = "unknown_upgrade";
                return false;
            }
            if (progress.Level < upgrade.RequiredLevel)
            {
                error = "level_too_low";
                return false;
            }
            int maxPurchases = GetEffectiveMaxPurchases(upgrade);
            if (maxPurchases > 0 && progress.PurchasedUpgradeIds.Count(id => id == upgradeId) >= maxPurchases)
            {
                error = "max_purchases_reached";
                return false;
            }
            if (progress.UnspentPoints <= 0)
            {
                error = "no_points";
                return false;
            }

            progress.PurchasedUpgradeIds.Add(upgradeId);
            progress.UnspentPoints--;
            error = "";
            return true;
        }

        /// <summary>
        /// Refunds all of this skill's purchased upgrades (never its automatic baseline growth,
        /// which isn't opt-out) so the points can be spent differently. Charging a cost for this is
        /// the caller's responsibility - this only resets the progress state itself.
        /// </summary>
        public static void Respec(Character character, string skillId)
        {
            var progress = GetOrCreate(character, skillId);
            progress.PurchasedUpgradeIds.Clear();
            RecalculateLevelAndPoints(character, skillId);
        }

        /// <summary>
        /// Builds the character-specific effective Skill - the shared (target-value) template
        /// adjusted for this character's base-nerf fade, automatic post-target growth, and
        /// purchased upgrades - without mutating the template itself (every character of this class
        /// holds the same Skill instance from SkillFactory, see Skill.CloneWithDeltas).
        /// Side-effect-free - safe to call from pure lookups (SkillSlotService.ResolveById,
        /// GameHub.ResolveCastableSkill), not just casting. Always resolves to a clone (even at
        /// level 1 with nothing purchased) since the base-nerf fade means level 1 never equals the
        /// raw authored template unless the nerf constants above are set to zero.
        /// </summary>
        public static Skill ResolveEffectiveSkill(Character character, Skill baseSkill)
        {
            var progress = character.SkillProgress.FirstOrDefault(p => p.SkillId == baseSkill.Id);
            // never past the character's level (a stored level from before a cap counts as capped)
            int level = Math.Min(progress?.Level ?? Math.Max(1, baseSkill.MinLevel), EffectiveLevelCap(character));

            // 0 at level 1, 1 once the cost fade is over at NerfFadeReferenceLevel.
            float fade = NerfFadeReferenceLevel <= 1 ? 1f
                : Math.Clamp((level - 1) / (float)(NerfFadeReferenceLevel - 1), 0f, 1f);

            float levelPower = LevelPower(level);
            float upgradePower = 0f, aggroDelta = 0f;

            int targetManaCost = baseSkill.ManaCost;
            int fadedManaCost = level < NerfFadeReferenceLevel
                ? (int)Math.Round(targetManaCost * (1f + BaseManaCostSurchargeFraction * (1f - fade)))
                : targetManaCost;
            int manaCostDelta = fadedManaCost - targetManaCost;

            int cooldownDelta = level < NerfFadeReferenceLevel
                ? (int)Math.Round(BaseCooldownBonusTurns * (1f - fade))
                : 0;

            int castTimeDelta = 0, recoveryTimeDelta = 0;
            var addedEffects = new List<SkillEffectEntry>();

            if (progress != null)
            {
                foreach (var upgradeId in progress.PurchasedUpgradeIds)
                {
                    var upgrade = baseSkill.UpgradeOptions.FirstOrDefault(u => u.Id == upgradeId);
                    if (upgrade == null) continue; // stale/removed upgrade id (e.g. content changed) - skip, don't throw

                    upgradePower += upgrade.PowerPercent;
                    aggroDelta += upgrade.AggroDelta;
                    manaCostDelta += upgrade.ManaCostDelta;
                    cooldownDelta += upgrade.CooldownDelta;
                    castTimeDelta += upgrade.CastTimeDelta;
                    recoveryTimeDelta += upgrade.RecoveryTimeDelta;
                    addedEffects.AddRange(upgrade.AddedEffects);
                }
            }

            // v0.3 gear sets: bonuses from the character's equipped set pieces.
            var setBonus = Myria.Lib.Core.Services.Regestries.ItemSetRegistry.BonusFor(character, baseSkill.Id);
            manaCostDelta += (int)Math.Round(baseSkill.ManaCost * setBonus.ManaCost);
            cooldownDelta += setBonus.Cooldown;
            aggroDelta += setBonus.Aggro;

            float upgrades = 1f + upgradePower;
            float power = levelPower * upgrades * (1f + setBonus.Power);
            float effects = levelPower * upgrades * (1f + setBonus.EffectPower);
            float percents = upgrades * (1f + setBonus.EffectPower);

            if (power == 1f && effects == 1f && percents == 1f && manaCostDelta == 0 && cooldownDelta == 0
                && castTimeDelta == 0 && recoveryTimeDelta == 0 && addedEffects.Count == 0
                && setBonus.EffectDuration == 0 && setBonus.BuffMinutes == 0 && aggroDelta == 0f)
                return baseSkill; // level 1, nothing purchased, no set - the template is exact

            return baseSkill.CloneWithDeltas(power, effects, percents, manaCostDelta, cooldownDelta, castTimeDelta,
                recoveryTimeDelta, addedEffects, setBonus.EffectPower, setBonus.EffectDuration, setBonus.BuffMinutes, aggroDelta);
        }
    }
}
