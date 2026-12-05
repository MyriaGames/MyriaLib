using Myria.Lib.Core.Entities.Effects;
using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Systems.Enums;
using Myria.Lib.Core.Systems.Interfaces;
using System.Text.Json.Serialization;

namespace Myria.Lib.Core.Entities
{
    public abstract class CombatEntity : ICombatant
    {
        public string Name { get; set; }
        public Stats Stats { get; set; } = new();
        public int CurrentHealth { get; set; }
        public int CurrentMana { get; set; }

        [JsonIgnore]
        public List<ActiveEffect> ActiveEffects { get; } = new();

        // Override in subclasses to inject class-level stat bonuses
        protected virtual int ExtraSTR => 0;
        protected virtual int ExtraDEX => 0;
        protected virtual int ExtraEND => 0;
        protected virtual int ExtraINT => 0;
        protected virtual int ExtraSPR => 0;
        protected virtual int ExtraBaseHealth => 0;
        protected virtual int ExtraBaseMana   => 0;

        // Returns the flat stat bonus granted by currently active StatBuff effects.
        public int GetEffectStatBonus(string stat) => ActiveEffects
            .Where(e => e.Type == EffectType.StatBuff
                     && e.StatName.Equals(stat, StringComparison.OrdinalIgnoreCase))
            .Sum(e => (int)e.Magnitude);

        /// <summary>The percent bonus from active StatBuff effects named "<paramref name="stat"/>%"
        /// (Magnitude 0.3 = +30%; negative for debuffs).</summary>
        public float GetEffectStatPercent(string stat)
        {
            string name = stat + DerivedStat.PercentSuffix;
            return ActiveEffects
                .Where(e => e.Type == EffectType.StatBuff && e.StatName.Equals(name, StringComparison.OrdinalIgnoreCase))
                .Sum(e => e.Magnitude);
        }

        /// <summary>The class's bonus to calculated stat <paramref name="stat"/> (see
        /// <see cref="Characters.ClassProfile.Modifiers"/>); only characters have one.</summary>
        protected virtual StatModifier ClassStatModifier(string stat) => StatModifier.Zero;

        /// <summary>
        /// Everything that raises calculated stat <paramref name="stat"/> (a <see cref="DerivedStat"/> id):
        /// the class, the worn gear (flat and percent) and active buffs/debuffs ("DEF" flat, "DEF%" percent).
        /// The stat is then (value from the base stats + Flat) × (1 + Percent).
        /// </summary>
        public StatModifier GetStatModifier(string stat)
        {
            var mod = ClassStatModifier(stat);
            foreach (var g in ActiveGear)
                mod += new StatModifier(g.Bonuses.FlatFor(stat), g.Bonuses.PercentFor(stat));
            return mod + new StatModifier(GetEffectStatBonus(stat), GetEffectStatPercent(stat));
        }

        /// <summary>Calculated stat <paramref name="stat"/> built on <paramref name="baseValue"/>.</summary>
        protected float Derived(string stat, float baseValue) => GetStatModifier(stat).Apply(baseValue);

        // Full stat totals — race base + player investment + class bonus + gear bonuses + active effects
        public int TotalSTR => Stats.TotalStrength    + ExtraSTR + GetBonusFromGear(g => g.Bonuses.STR) + GetEffectStatBonus("STR");
        public int TotalDEX => Stats.TotalDexterity   + ExtraDEX + GetBonusFromGear(g => g.Bonuses.DEX) + GetEffectStatBonus("DEX");
        public int TotalEND => Stats.TotalEndurance   + ExtraEND + GetBonusFromGear(g => g.Bonuses.END) + GetEffectStatBonus("END");
        public int TotalINT => Stats.TotalIntelligence + ExtraINT + GetBonusFromGear(g => g.Bonuses.INT) + GetEffectStatBonus("INT");
        public int TotalSPR => Stats.TotalSpirit      + ExtraSPR + GetBonusFromGear(g => g.Bonuses.SPR) + GetEffectStatBonus("SPR");

        // MaxHealth/MaxMana live here so gear HP/MP bonuses are included
        public int MaxHealth
        {
            get
            {
                var m = GetStatModifier(DerivedStat.HP);
                return (int)Math.Round(Math.Max(1f, (Stats.BaseHealth + ExtraBaseHealth + TotalEND * 5 + m.Flat) * HealthMultiplier * (1f + LastingHpPercent + m.Percent)));
            }
        }

        /// <summary>
        /// Fight length (v0.3): every combatant's max HP - players and monsters alike - is multiplied
        /// by this, while attack and damage stay as they are, so fights last proportionally longer.
        /// 1 = the old fight length.
        /// </summary>
        public static float HealthMultiplier { get; set; } = 2f;

        /// <summary>
        /// Flat healing (heal skills, regeneration, flat potions) is multiplied by this - deliberately
        /// less than <see cref="HealthMultiplier"/>: longer fights give healers more turns, so full
        /// scaling made fights easier. Percentage heals (potions) follow max HP on their own.
        /// </summary>
        public static float HealMultiplier { get; set; } = 1f;

        /// <summary>A flat heal amount scaled to <see cref="HealMultiplier"/>.</summary>
        public static int ScaleHeal(int amount) => (int)Math.Round(amount * HealMultiplier);
        public int MaxMana
        {
            get
            {
                var m = GetStatModifier(DerivedStat.MP);
                return (int)Math.Round(Math.Max(0f, (Stats.BaseMana + ExtraBaseMana + TotalSPR * 5 + m.Flat) * (1f + LastingMpPercent + m.Percent)));
            }
        }

        /// <summary>Max HP/MP raise from lasting buffs (fractions, 0.05 = +5%); only characters have them.</summary>
        protected virtual float LastingHpPercent => 0f;
        protected virtual float LastingMpPercent => 0f;

        public bool IsAlive => CurrentHealth > 0;

        // Every worn piece by slot key (EquipmentType.AllSlots: Weapon, OffHand, Helmet, Armor, Gloves,
        // Pants, Boots, Ring1-Ring6, Accessory, Tool:Ore/Tree/Herb - v0.3 revamp). Serialized as
        // "Equipment" (a JSON save holds every slot); GetBonusFromGear sums whatever is in it.
        [JsonIgnore]
        public Dictionary<string, EquipmentItem?> Equipped { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>The JSON form of <see cref="Equipped"/> (empty slots left out).</summary>
        [JsonPropertyName("Equipment")]
        public Dictionary<string, EquipmentItem> Equipment
        {
            get => Equipped.Where(kv => kv.Value != null).ToDictionary(kv => kv.Key, kv => kv.Value!, StringComparer.OrdinalIgnoreCase);
            set { Equipped.Clear(); foreach (var (slot, item) in value ?? new()) Equipped[slot] = item; }
        }

        /// <summary>The primary weapon (main hand).</summary>
        [JsonIgnore]
        public EquipmentItem? WeaponSlot
        {
            get => Equipped.GetValueOrDefault(EquipmentType.Weapon);
            set => Equipped[EquipmentType.Weapon] = value;
        }
        /// <summary>The secondary weapon (off-hand).</summary>
        [JsonIgnore]
        public EquipmentItem? OffHandSlot
        {
            get => Equipped.GetValueOrDefault(EquipmentType.OffHand);
            set => Equipped[EquipmentType.OffHand] = value;
        }
        /// <summary>The chestplate.</summary>
        [JsonIgnore]
        public EquipmentItem? ArmorSlot
        {
            get => Equipped.GetValueOrDefault(EquipmentType.Armor);
            set => Equipped[EquipmentType.Armor] = value;
        }
        /// <summary>The amulet.</summary>
        [JsonIgnore]
        public EquipmentItem? AccessorySlot
        {
            get => Equipped.GetValueOrDefault(EquipmentType.Accessory);
            set => Equipped[EquipmentType.Accessory] = value;
        }

        /// <summary>The piece in slot <paramref name="slotKey"/> (null when empty).</summary>
        public EquipmentItem? InSlot(string slotKey) => Equipped.GetValueOrDefault(slotKey);

        /// <summary>
        /// Each combat value comes from one stat (v0.3): STR -> ATK, END -> DEF, INT -> MATK,
        /// SPR -> MDEF, x3 each. It used to be 2x the main stat plus the other one (ATK = 2 STR +
        /// END), so tanky END builds hit as hard as strength builds; x3 keeps the old ATK+DEF total.
        /// HP still comes from END and MP from SPR (see MaxHealth/MaxMana).
        /// </summary>
        public const int StatToCombatValue = 3;

        public int TotalPhysicalAttack  => (int)Derived(DerivedStat.ATK,  TotalSTR * StatToCombatValue);
        public int TotalPhysicalDefense => (int)Derived(DerivedStat.DEF,  TotalEND * StatToCombatValue);
        public int TotalMagicAttack     => (int)Derived(DerivedStat.MATK, TotalINT * StatToCombatValue);
        public int TotalMagicDefense    => (int)Derived(DerivedStat.MDEF, TotalSPR * StatToCombatValue);

        /// <summary>What DEX-scaled skills scale from: the ATK shape built on DEX instead of STR
        /// (1.5x DEX plus the ATK bonuses). Raw DEX left them far behind ATK-scaled skills; 3x
        /// overshot (a Rogue did 70% of a group's damage). 1.5 puts the Hunter level with the Archer.</summary>
        public int DexterityAttack      => (int)Derived(DerivedStat.ATK, TotalDEX * DexSkillMultiplier);

        /// <summary>
        /// What SPR-scaled skills (heals, wards, Wind Gust) scale from (v0.3): SPR plus a share of the
        /// flat MATK bonuses (<see cref="SpiritGearShare"/> per point). Raw SPR left healers'
        /// gear out of their heals once gear got strong; without MATK gear it's plain SPR.
        /// </summary>
        public int SpiritPower => TotalSPR + (int)(GetStatModifier(DerivedStat.MATK).Flat * SpiritGearShare);

        /// <summary>SPR per point of gear/buff MATK in <see cref="SpiritPower"/> (tuned by simulation;
        /// 1/3 - the stat-to-combat-value rate - let a well-geared Cleric heal through any dungeon alone).</summary>
        public static float SpiritGearShare { get; set; } = 1f / 3f;

        /// <summary>DEX per point of <see cref="DexterityAttack"/> (tuned by simulation).</summary>
        public static float DexSkillMultiplier { get; set; } = 1.5f;
        public int TotalAim             => (int)Derived(DerivedStat.AIM, TotalDEX);
        public int TotalEvasion         => (int)Derived(DerivedStat.EVA, TotalDEX * 0.85f);

        /// <summary>Highest crit and block chance anything can reach.</summary>
        public const float MaxChance = 0.75f;

        /// <summary>Crit chance of a strike: 10% + DEX/500 (at most 30%) plus the crit bonuses, at most
        /// <see cref="MaxChance"/>. Only players crit (see <see cref="Systems.CombatSystem.Roll"/>).</summary>
        public float CritChance =>
            MathF.Min(MaxChance, Derived(DerivedStat.CRIT, MathF.Min(0.30f, 0.10f + TotalDEX / 500f)));

        /// <summary>What a critical hit multiplies damage by: <see cref="Systems.CombatSystem.CritMultiplier"/>
        /// plus the crit damage bonuses.</summary>
        public float CritDamageMultiplier => Derived(DerivedStat.CRITDMG, Systems.CombatSystem.CritMultiplier);

        /// <summary>Chance to block a strike (half damage): only from bonuses (shields, class, buffs),
        /// at most <see cref="MaxChance"/>. It used to come from gear STR/END/INT, which no item meant.</summary>
        public float BlockChance => MathF.Min(MaxChance, Derived(DerivedStat.BLOCK, 0f));

        /// <summary>Share of the damage this combatant deals that heals it back.</summary>
        public float LifeStealFraction => Derived(DerivedStat.LIFESTEAL, 0f);

        /// <summary>What this combatant's heals are multiplied by: (1 + flat) × (1 + percent) heal power.</summary>
        public float HealPowerMultiplier
        {
            get { var m = GetStatModifier(DerivedStat.HEAL); return MathF.Max(0f, (1f + m.Flat) * (1f + m.Percent)); }
        }

        /// <summary>Extra damage (fraction) when striking from behind - Mono only.</summary>
        public float BackAttackDamage => Derived(DerivedStat.BACKDMG, 0f);

        /// <summary>Extra crit chance when striking from behind - Mono only.</summary>
        public float BackAttackCrit => Derived(DerivedStat.BACKCRIT, 0f);

        public virtual void TakeDamage(int amount)
        {
            CurrentHealth = Math.Max(0, CurrentHealth - amount);
        }

        public virtual int Heal(int amount, string? source = null)
        {
            int actual = Math.Min(Math.Max(0, amount), MaxHealth - CurrentHealth);
            if (actual > 0) CurrentHealth += actual;
            return actual;
        }

        public virtual int RestoreMana(int amount, string? source = null)
        {
            int actual = Math.Min(Math.Max(0, amount), MaxMana - CurrentMana);
            if (actual > 0) CurrentMana += actual;
            return actual;
        }

        public virtual int DealPhysicalDamage() => TotalPhysicalAttack;
        public virtual int DefandPhysical()      => TotalPhysicalDefense;
        public virtual float GetBlockChance()    => BlockChance;
        /// <summary>Instinct passive dodge (see <see cref="Systems.CombatSystem.HitChance"/>); only some classes have it.</summary>
        public virtual float InstinctDodge       => 0f;

        /// <summary>The level gear is checked against (see <see cref="EquipmentItem.RequiredLevel"/>):
        /// a character's level; everything else wears its gear unchecked.</summary>
        [JsonIgnore]
        public virtual int GearLevel => int.MaxValue;

        /// <summary>Equipped pieces that count: worn pieces whose required level is reached.</summary>
        [JsonIgnore]
        public IEnumerable<EquipmentItem> ActiveGear =>
            Equipped.Values.OfType<EquipmentItem>().Where(i => i.RequiredLevel <= GearLevel);

        public int GetBonusFromGear(Func<EquipmentItem, int> selector)
            => ActiveGear.Sum(selector);

        public float GetBonusFromGear(Func<EquipmentItem, float> selector)
            => ActiveGear.Sum(selector);
    }
}
