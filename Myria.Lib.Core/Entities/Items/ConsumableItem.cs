using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Systems;
using Myria.Lib.Core.Systems.Mods;

namespace Myria.Lib.Core.Entities.Items
{
    public class ConsumableItem : Item
    {
        /// <summary>v0.3: using an item in a fight is free (it doesn't cost the turn), but after one
        /// the character has to wait this many of their turns before the next - one potion every other
        /// turn, so nobody heals back to full mid-fight. Same counting as a skill's Cooldown.</summary>
        public const int CombatCooldown = 1;

        /// <summary>The key fights store the item cooldown under, next to the skill cooldowns.</summary>
        public const string CombatCooldownKey = "item:consumable";

        public int HealAmount { get; set; }
        /// <summary>Heal as a percentage of max HP (healing potions, v0.3) - a flat amount fell far
        /// behind HP growth (25 HP was under 2% of a level-10 fighter). Wins over HealAmount.</summary>
        public double HealPercent { get; set; }
        public int ManaRestore { get; set; }
        /// <summary>Mana as a percentage of max MP (mana potions, v0.3) - same reason as HealPercent. Wins over ManaRestore.</summary>
        public double ManaPercent { get; set; }
        /// <summary>Character level needed to use it (v0.3 potion tiers: 1 / 20 / 40); 0 = none.</summary>
        public int RequiredLevel { get; set; }

        /// <summary>Whether <paramref name="character"/> has reached <see cref="RequiredLevel"/>.</summary>
        public bool MeetsLevel(Character character) => character.Level >= RequiredLevel;

        /// <summary>The MP this item restores for <paramref name="character"/> (before the max-MP cap).</summary>
        public int ManaFor(Character character) =>
            ManaPercent > 0 ? (int)Math.Ceiling(character.MaxMana * ManaPercent / 100.0) : ManaRestore;

        /// <summary>The HP this item heals <paramref name="character"/> for (before the max-HP cap).</summary>
        public int HealFor(Character character) =>
            HealPercent > 0 ? (int)Math.Ceiling(character.MaxHealth * HealPercent / 100.0) : CombatEntity.ScaleHeal(HealAmount);
        public string? UseEffect { get; set; }
        /// <summary>
        /// uses the item and grants its effects
        /// </summary>
        /// <param name="player">player character</param>
        public override void Use(Character character)
        {
            if (ModItemUseEffectRegistry.TryUse(this, character))
            {
                GameEvents.FireItemUsed(character, this);
                return;
            }

            ApplyBaseEffect(character);
            GameEvents.FireItemUsed(character, this);
        }

        public void ApplyBaseEffect(Character character)
        {
            int heal = HealFor(character);
            if (heal > 0)
                character.Heal(heal, Id);

            int mana = ManaFor(character);
            if (mana > 0)
                character.RestoreMana(mana, Id);
        }

    }

}
