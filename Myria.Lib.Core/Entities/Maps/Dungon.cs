namespace Myria.Lib.Core.Entities.Maps
{
    public class Dungeon : MapArea
    {
        /// <summary>
        /// The dungeon's level band (v0.3): monsters grow stronger as the party's level climbs from
        /// <see cref="MinLevel"/> to <see cref="MaxLevel"/> (see <c>DungeonRules.LevelHealthPerLevel</c>),
        /// so the dungeon stays a fight across its band instead of going from deadly to trivial.
        /// Past the top they stop growing - outlevelling a dungeon still makes it easier.
        /// 0 = no level scaling.
        /// </summary>
        public int MinLevel { get; set; }
        public int MaxLevel { get; set; }

        /// <summary>How much tougher this dungeon's monsters are than their base stats, for every party
        /// size and level (v0.3): max-HP and damage multipliers, 1 = unchanged.</summary>
        public float HealthScale { get; set; } = 1f;
        public float DamageScale { get; set; } = 1f;

        /// <summary>Extra max-HP and damage multipliers for a player alone in this dungeon (v0.3), on top
        /// of <see cref="HealthScale"/>/<see cref="DamageScale"/>: how hard a solo run is here. Each
        /// dungeon needs its own - in a dungeon whose monsters hit lightly a healer alone heals through
        /// everything, while where they hit hard nobody gets through alone.</summary>
        public float SoloHealthScale { get; set; } = 1f;
        public float SoloDamageScale { get; set; } = 1f;

        /// <summary>How much stronger this dungeon's monsters are than their templates in STR, END, INT,
        /// SPR and base HP (v0.3), on top of level scaling. Dungeon gear grows about x3 per dungeon, and
        /// players' power with it; the monsters keep up through their stats (their defense too, so a
        /// party's attack doesn't simply outgrow them). 1 = unchanged.</summary>
        public float StatScale { get; set; } = 1f;

        /// <summary>How steeply this dungeon's monsters grow across its level band (v0.3; see
        /// <c>DungeonRules.LevelStatExponent</c>, used when 0). Players change gear inside a band - the
        /// dungeon's own drops are about x3 what they came in with - so the monsters grow faster than
        /// the level ratio alone.</summary>
        public float LevelExponent { get; set; }
    }
}
