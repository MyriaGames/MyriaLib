using Myria.Lib.Core.Entities.Skills;
using Myria.Lib.Core.Systems.Enums;

namespace Myria.Lib.Core.Models
{
    /// <summary>
    /// Definition of a base rune as loaded from JSON.
    /// A base rune is the starting point that players can expand by adding runic words.
    /// Class-specific — players receive all base runes for their class at character creation.
    /// </summary>
    public class BaseRuneData
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";

        /// <summary>The root <see cref="RuneWord.Id"/> that defines this rune's core meaning.</summary>
        public string CoreWordId { get; set; } = "";

        /// <summary>The player class that has access to this base rune.</summary>
        public string Class { get; set; } = "";

        public int BaseManaCost { get; set; }
        /// <summary>Damage the rune adds to the caster's attack (like Skill.Damage).</summary>
        public float BaseDamage { get; set; }
        /// <summary>Heal of a healing rune (like Skill.Heal).</summary>
        public float BaseHeal { get; set; }

        /// <summary>"ATK", "MATK", "INT", "SPR", etc. — same keys as <see cref="Skill.StatToScaleFrom"/>.</summary>
        public string StatToScaleFrom { get; set; } = "MATK";

        public string Target { get; set; } = "SingleEnemy";
        public bool IsHealing { get; set; } = false;
    }
}
