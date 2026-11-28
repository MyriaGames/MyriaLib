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
    }
}
