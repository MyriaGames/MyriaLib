using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Skills;
using Myria.Lib.Core.Models;
using Myria.Lib.Core.Systems;
using Myria.Lib.Core.Systems.Enums;
using Myria.Lib.Core.Utils;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Myria.Lib.Core.Services.Builder
{
    public static class SkillFactory
    {
        /// <summary>Platform id of the turn-based clients (Wpf, Console) and their realm.</summary>
        public const string Classic = "classic";
        /// <summary>Platform id of the real-time client (Mono) and its realm.</summary>
        public const string Mono = "mono";

        /// <summary>
        /// Which client this process runs (v0.3 class rework): skills marked for another platform aren't
        /// learned (the Hunter lays traps in Mono; Wpf, which can't show traps, gets extra area attacks).
        /// Default <see cref="Classic"/>; Mono and its realm set <see cref="Mono"/> at startup.
        /// </summary>
        public static string ClientPlatform { get; set; } = Classic;

        /// <summary>Whether a skill with <paramref name="platform"/> exists on this client.</summary>
        public static bool IsOnThisClient(string? platform) =>
            string.IsNullOrEmpty(platform) || platform.Equals(ClientPlatform, StringComparison.OrdinalIgnoreCase);

        private static List<Skill> _skills = new();
        private static Dictionary<string, Skill> _skillsById = new();
        // private static List<BaseSkill> _baseSkills = new();

        public static void LoadSkills(string path = "Data/common/skills.json")
        {
            if (!File.Exists(path))
            {
                GameLog.Error($"Skills file not found at '{path}' — no skills loaded.");
                _skills = new();
                _skillsById = new();
                return;
            }

            var skillJson = File.ReadAllText(path);
            var jsonOptions = new JsonSerializerOptions
            {
                Converters = { new JsonStringEnumConverter() }
            };
            var skillData = JsonSerializer.Deserialize<List<SkillData>>(skillJson, jsonOptions);
            if (skillData == null)
            {
                GameLog.Error($"Failed to deserialize skills from '{path}'.");
                _skills = new();
                _skillsById = new();
                return;
            }

            LoadSkills(skillData);
        }

        /// <summary>Loads skills from already-parsed data (e.g. read from a database).</summary>
        public static void LoadSkills(List<SkillData> skillData)
        {
            _skills = skillData.Select(d => new Skill
            {
                Id              = d.Id,
                Name            = d.Name,
                Description     = d.Description,
                Class           = d.Class,
                ManaCost        = d.ManaCost,
                Type            = Enum.Parse<SkillType>(d.Type),
                Target          = d.Target,
                Damage          = d.Damage,
                Heal            = d.Heal,
                StatToScaleFrom = d.StatToScaleFrom,
                MinLevel        = d.MinLevel,
                Platform        = string.IsNullOrWhiteSpace(d.Platform) ? null : d.Platform.Trim().ToLowerInvariant(),
                Range           = d.Range,
                IsHealing       = d.IsHealing,
                AggroModifier   = d.AggroModifier,
                Cooldown        = d.Cooldown,
                Effects         = d.Effects,
                UpgradeOptions  = d.UpgradeOptions,
                LastingBuff     = d.LastingBuff,
            }).ToList();

            _skillsById = _skills.ToDictionary(s => s.Id);
        }

        /// <summary>Returns a skill by ID, or <c>null</c> if not found.</summary>
        /// <summary>Every loaded skill template.</summary>
        public static IReadOnlyList<Skill> All => _skills;

        public static Skill? GetSkill(string id) =>
            _skillsById.TryGetValue(id, out var skill) ? skill : null;

        public static List<Skill> GetSkillsFor(Character character)
        {
            return _skills.Where(s => s.Class.Equals(character.Class, StringComparison.OrdinalIgnoreCase) && s.MinLevel <= character.Level
                                      && IsOnThisClient(s.Platform)).ToList();
        }
        //public static List<BaseSkill> GetBaseSkillsFor(Character character)
        //{
        //    return _baseSkills
        //        .Where(bs => bs.Class == character.Class && bs.RequiredLevel <= character.Level)
        //        .ToList();
        //}
        public static void UpdateSkills(Character character)
        {
            // Remove any skills that don't belong to the character's current class.
            // This cleans up wrong skills set before the class was known (e.g. from saves
            // written with a stale default class) without touching combined/composite skills.
            character.Skills.RemoveAll(s => !s.Class.Equals(character.Class, StringComparison.OrdinalIgnoreCase));
            // ...and skills of another client (a Mono trap in a Wpf save), or ones no longer in the data.
            character.Skills.RemoveAll(s => !IsOnThisClient(GetSkill(s.Id)?.Platform ?? s.Platform)
                                         || (_skillsById.Count > 0 && !_skillsById.ContainsKey(s.Id)));
            // Learned skills follow the current data: a local save stores whole skill objects, so a skill
            // changed since (the class rework turned the Souls Knight's strikes magical) used to keep its
            // old values there. Templates are what LearnSkill stores anyway.
            for (int i = 0; i < character.Skills.Count; i++)
                if (_skillsById.TryGetValue(character.Skills[i].Id, out var template))
                    character.Skills[i] = template;

            var unlocked = GetSkillsFor(character);
            foreach (var skill in unlocked)
            {
                character.LearnSkill(skill);
            }

            if (character.Class.Equals(CharacterClass.RunicMage, StringComparison.OrdinalIgnoreCase))
                BaseRuneService.GrantBaseRunes(character);
        }

    }

}
