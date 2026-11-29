using Myria.Lib.Core.Entities.Effects;
using Myria.Lib.Core.Systems;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Myria.Lib.Core.Services.Builder
{
    public static class EffectFactory
    {
        private static Dictionary<string, EffectDefinition> _definitions =
            new(StringComparer.OrdinalIgnoreCase);

        public static void LoadEffects(string path = "Data/common/effects.json")
        {
            if (!File.Exists(path))
            {
                GameLog.Error($"Effects file not found at '{path}' — no effects loaded.");
                _definitions = new(StringComparer.OrdinalIgnoreCase);
                return;
            }

            var json = File.ReadAllText(path);
            var jsonOptions = new JsonSerializerOptions
            {
                Converters = { new JsonStringEnumConverter() }
            };
            var list = JsonSerializer.Deserialize<List<EffectDefinition>>(json, jsonOptions);
            if (list == null)
            {
                GameLog.Error($"Failed to deserialize effects from '{path}'.");
                _definitions = new(StringComparer.OrdinalIgnoreCase);
                return;
            }

            LoadEffects(list);
        }

        /// <summary>Loads effect definitions from already-parsed data (e.g. read from a database).</summary>
        public static void LoadEffects(List<EffectDefinition> list)
        {
            _definitions = list.ToDictionary(d => d.Id, d => d, StringComparer.OrdinalIgnoreCase);
        }

        public static EffectDefinition? GetDefinition(string id)
            => _definitions.TryGetValue(id, out var def) ? def : null;

        /// <summary>Effects whose magnitude is a fraction (of damage, of max HP, of aggro), not a flat
        /// amount: skill levels don't grow them.</summary>
        public static bool IsPercentEffect(EffectType type) =>
            type is EffectType.LifeSteal or EffectType.ManaSiphon or EffectType.Resurrection or EffectType.Aggro;

        /// <summary>The effect <paramref name="id"/> as <paramref name="skill"/> (an effective skill) applies
        /// it (v0.3 revamp): the effect's fixed magnitude times the skill's <see cref="Myria.Lib.Core.Entities.Skills.Skill.EffectScale"/>
        /// (skill level, upgrades, gear sets) - or its PercentEffectScale for percentage effects - plus
        /// the gear sets' extra turns. Caster stats don't change effects anymore.</summary>
        public static ActiveEffect? CreateEffect(string id, Myria.Lib.Core.Entities.Skills.Skill skill)
        {
            var def = GetDefinition(id);
            if (def == null) return null;
            var effect = CreateEffect(id, skill.Id, IsPercentEffect(def.Type) ? skill.PercentEffectScale : skill.EffectScale);
            if (effect != null && skill.EffectDurationBonus != 0)
                effect.TurnsRemaining = Math.Max(1, effect.TurnsRemaining + skill.EffectDurationBonus);
            return effect;
        }

        /// <summary>The effect <paramref name="id"/> with its magnitude times <paramref name="scale"/>.</summary>
        public static ActiveEffect? CreateEffect(string id, string sourceSkillId = "", float scale = 1f)
        {
            var def = GetDefinition(id);
            if (def == null) return null;

            float magnitude = def.Magnitude * scale;

            return new ActiveEffect
            {
                DefinitionId   = def.Id,
                Name           = def.Name,
                Type           = def.Type,
                TurnsRemaining = def.Duration,
                Magnitude      = magnitude,
                StatName       = def.StatName,
                SourceSkillId  = sourceSkillId,
            };
        }
    }
}
