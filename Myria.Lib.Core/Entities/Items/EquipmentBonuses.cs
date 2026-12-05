namespace Myria.Lib.Core.Entities.Items
{
    public struct EquipmentBonuses
    {
        public int HP { get; set; }
        public int MP { get; set; }

        // Core stat bonuses
        public int STR { get; set; }
        public int DEX { get; set; }
        public int END { get; set; }
        public int INT { get; set; }
        public int SPR { get; set; }

        // Derived combat bonuses (flat; see DerivedStat)
        public int ATK { get; set; }
        public int DEF { get; set; }
        public int MATK { get; set; }
        public int MDEF { get; set; }
        public int Aim { get; set; }
        public int Evasion { get; set; }
        // Chances and shares on gear are in percent points, as items.json has always stored crit
        // (a dagger's "BaseBonusCrit": 4.5 = +4.5% crit chance); FlatFor/PercentFor turn them into fractions.

        /// <summary>Crit chance in percent points (4.5 = +4.5%).</summary>
        public float Crit { get; set; }
        /// <summary>Block chance in percent points (10 = +10%).</summary>
        public float Block { get; set; }
        /// <summary>Crit damage in percent points (25 = crits deal +25% of a hit more).</summary>
        public float CritDamage { get; set; }
        /// <summary>Share of dealt damage healed back, in percent points.</summary>
        public float LifeSteal { get; set; }
        /// <summary>Heal power in percent points (10 = heals +10%).</summary>
        public float HealPower { get; set; }

        /// <summary>
        /// Percent bonuses to calculated stats, keyed by <see cref="DerivedStat"/> id
        /// in percent points ({ "DEF": 10 } = +10% DEF). Null when the piece has none.
        /// </summary>
        public Dictionary<string, float>? Percent { get; set; }

        /// <summary>The flat bonus this piece gives to calculated stat <paramref name="stat"/> (chances and
        /// shares as fractions).</summary>
        public readonly float FlatFor(string stat) => stat.ToUpperInvariant() switch
        {
            DerivedStat.HP        => HP,
            DerivedStat.MP        => MP,
            DerivedStat.ATK       => ATK,
            DerivedStat.DEF       => DEF,
            DerivedStat.MATK      => MATK,
            DerivedStat.MDEF      => MDEF,
            DerivedStat.AIM       => Aim,
            DerivedStat.EVA       => Evasion,
            DerivedStat.CRIT      => Crit / 100f,
            DerivedStat.BLOCK     => Block / 100f,
            DerivedStat.CRITDMG   => CritDamage / 100f,
            DerivedStat.LIFESTEAL => LifeSteal / 100f,
            DerivedStat.HEAL      => HealPower / 100f,
            _                     => 0f,
        };

        /// <summary>The percent bonus this piece gives to calculated stat <paramref name="stat"/>, as a fraction.</summary>
        public readonly float PercentFor(string stat) =>
            Percent != null && Percent.TryGetValue(stat, out var p) ? p / 100f : 0f;

        // Returns a scaled copy — used when applying upgrade levels
        public EquipmentBonuses Scale(float multiplier) => new()
        {
            HP      = (int)(HP   * multiplier),
            MP      = (int)(MP   * multiplier),
            STR     = (int)(STR  * multiplier),
            DEX     = (int)(DEX  * multiplier),
            END     = (int)(END  * multiplier),
            INT     = (int)(INT  * multiplier),
            SPR     = (int)(SPR  * multiplier),
            ATK     = (int)(ATK  * multiplier),
            DEF     = (int)(DEF  * multiplier),
            MATK    = (int)(MATK * multiplier),
            MDEF    = (int)(MDEF * multiplier),
            Aim     = (int)(Aim  * multiplier),
            Evasion = (int)(Evasion * multiplier),
            Crit    = Crit  * multiplier,
            Block   = Block * multiplier,
            CritDamage = CritDamage * multiplier,
            LifeSteal  = LifeSteal  * multiplier,
            HealPower  = HealPower  * multiplier,
            Percent    = Percent?.ToDictionary(kv => kv.Key, kv => kv.Value * multiplier, StringComparer.OrdinalIgnoreCase),
        };
    }
}
