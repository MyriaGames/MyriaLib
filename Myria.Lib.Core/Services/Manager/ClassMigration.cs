using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Services.Builder;
using Myria.Lib.Core.Systems.Enums;

namespace Myria.Lib.Core.Services.Manager
{
    /// <summary>
    /// v0.3 class rework (2026-12-05). Renamed classes (Knight -> Guardian) are renamed on load - the class,
    /// its class XP and the learned skills keep everything. Characters of a removed class (Elemental, Arcane
    /// and Runic Mage) keep it until they choose a new class (<see cref="TryChooseNewClass"/>); clients send
    /// them to a class choice first (<see cref="NeedsNewClass"/>). Runs on every load path through
    /// <see cref="RaceMigration.Apply"/>.
    /// </summary>
    public static class ClassMigration
    {
        /// <summary>Renames a renamed class (and its class XP and skills). Returns whether anything changed.</summary>
        public static bool Apply(Character character)
        {
            bool changed = false;
            foreach (var (oldId, newId) in CharacterClass.Renamed)
            {
                if (character.ClassXp.Remove(oldId, out long xp))
                {
                    character.ClassXp[newId] = character.ClassXp.GetValueOrDefault(newId) + xp;
                    changed = true;
                }
                // Learned skills aren't touched here: UpdateSkills below swaps them for the renamed class's
                // templates (skill progress is kept by skill id). They may be shared templates - never edit them.
                if (character.Class.Equals(oldId, StringComparison.OrdinalIgnoreCase))
                {
                    character.Class = newId;
                    changed = true;
                }
            }
            if (changed) SkillFactory.UpdateSkills(character);
            return changed;
        }

        /// <summary>Whether the character's class no longer exists (removed, or a mod class that isn't
        /// loaded) - it must choose a new class before playing.</summary>
        public static bool NeedsNewClass(Character character) =>
            !ClassProfile.All.ContainsKey(character.Class);

        /// <summary>
        /// The free class choice of a character whose class was removed: no cooldown, and all the class XP of
        /// the removed class moves to the new one (the player didn't choose to leave it). Only while
        /// <see cref="NeedsNewClass"/>; the race must allow the new class.
        /// </summary>
        public static bool TryChooseNewClass(Character character, string newClass)
        {
            if (!NeedsNewClass(character)) return false;
            if (!ClassProfile.All.ContainsKey(newClass) || !ClassManager.IsClassAllowed(character.Race, newClass)) return false;

            character.ClassXp.Remove(character.Class, out long xp);
            character.LastClassChanged = DateTime.MinValue;
            if (!ClassManager.SetClass(character, newClass)) return false;
            if (xp > 0) ClassManager.GrantClassXp(character, newClass, xp);
            character.LastClassChanged = DateTime.MinValue;   // the next normal change isn't delayed by this one
            return true;
        }
    }
}
