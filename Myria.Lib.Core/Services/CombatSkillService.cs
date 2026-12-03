using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Skills;

namespace Myria.Lib.Core.Services
{
    /// <summary>
    /// The skills a character can use in a fight. v0.3 (user, 2026-12-03): the skill-slot bar is gone -
    /// every skill of the character's class whose level has been reached is usable.
    /// </summary>
    public static class CombatSkillService
    {
        /// <summary>
        /// Every learned skill of the character's class at or below its level, in unlock order, with the
        /// character's own leveling/upgrades applied (see SkillLevelingService.ResolveEffectiveSkill).
        /// Always resolves fresh: a skill's combat stats change when it levels up or gains an upgrade.
        /// </summary>
        public static IEnumerable<Skill> GetCombatSkills(Character character) =>
            character.Skills
                .Where(s => s.Class.Equals(character.Class, StringComparison.OrdinalIgnoreCase) && s.MinLevel <= character.Level)
                .OrderBy(s => s.MinLevel)
                .Select(s => SkillLevelingService.ResolveEffectiveSkill(character, s));
    }
}
