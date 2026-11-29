using Myria.Lib.Core.Entities.Effects;
using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Entities.Monsters;
using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Skills;
using Myria.Lib.Core.Services;
using Myria.Lib.Core.Services.Builder;
using Myria.Lib.Core.Services.Manager;
using Myria.Lib.Core.Systems.Enums;
using Myria.Lib.Core.Systems.Events;
using Myria.Lib.Core.Systems.Interfaces;

namespace Myria.Lib.Core.Systems
{
    public sealed class CombatEncounter
    {
        public Character Character { get; }
        public Monster Enemy { get; }

        public CombatPhase Phase { get; private set; } = CombatPhase.CharacterTurn;

        public int TurnsUntilActionExecutes { get; private set; } = 0;
        public int RecoveryTurnsRemaining { get; private set; } = 0;

        // Per-skill cooldowns for this fight only - reset every new encounter (never persisted on
        // Character), independent of RecoveryTurnsRemaining above (that's a universal "can the
        // character act at all" timer; this is "is THIS specific skill available"). Stored as
        // Cooldown+1 and decremented once per completed player action (see TickSkillCooldowns) so
        // a skill used on turn N is actually unusable for skill.Cooldown full turns afterward, not
        // skill.Cooldown-1. That +1 offset is the ONLY compensation needed for the guaranteed
        // same-turn decrement - GetSkillCooldownRemaining must return the raw stored value as-is;
        // subtracting again here (as an earlier version of this did) double-compensates and cuts
        // every skill's effective cooldown one turn short of what was authored.
        private readonly Dictionary<string, int> _skillCooldowns = new();

        public int GetSkillCooldownRemaining(string skillId) =>
            _skillCooldowns.TryGetValue(skillId, out var v) ? v : 0;

        public List<CombatLogEntry> Log { get; } = new();

        private Action? _pendingAction;
        private Dictionary<string, int> _dropnumbers = new Dictionary<string, int>();
        private List<Item> _drops = new List<Item>();
        public bool InventoryFull { get; set; } = false;
        public event EventHandler<MonsterKilledEventArgs>? MonsterKilled;

        /// <summary>
        /// The actual (level-scaled) XP granted to <see cref="Character"/> on victory — 0 until
        /// the encounter finishes. Read this instead of <see cref="Enemy"/>.Exp for anything
        /// XP-derived (UI display, bonus calculations): Enemy.Exp is the monster's raw base
        /// value before ScaleXp's level-difference scaling is applied.
        /// </summary>
        public long LastXpGained { get; private set; }

        public CombatEncounter(Character character, Monster enemy)
        {
            Character = character;
            Enemy = enemy;
            Enemy.ResetHealth(); // if you do that elsewhere, remove
            Log.Add(new CombatLogEntry("pg.fight.log.start", enemy.Name));
        }

        public void CharacterAttack()
        {
            if (Phase != CombatPhase.CharacterTurn) return;

            bool characterStunned = EffectProcessor.IsStunned(Character);
            foreach (var entry in EffectProcessor.Tick(Character))
                Log.Add(entry);

            if (!Character.IsAlive) { FinishCharacterLost(); return; }

            if (characterStunned)
            {
                Log.Add(new CombatLogEntry("pg.fight.effect.stunned", Character.Name));
                EndCharacterAction();
                return;
            }

            var (dmg, isCrit) = CombatSystem.CalculateDamageWithCrit(Character, Enemy);
            if (dmg <= 0)
                Log.Add(new CombatLogEntry("pg.fight.log.miss", Character.Name));
            else
            {
                Enemy.TakeDamage(dmg);
                Log.Add(isCrit
                    ? new CombatLogEntry("pg.fight.log.critHit", Character.Name, dmg)
                    : new CombatLogEntry("pg.fight.log.hit", Character.Name, dmg));
            }

            EndCharacterAction();
        }

        public bool CharacterBeginCast(Skill skill)
        {
            if (Phase != CombatPhase.CharacterTurn) return false;

            bool characterStunned = EffectProcessor.IsStunned(Character);
            foreach (var entry in EffectProcessor.Tick(Character))
                Log.Add(entry);

            if (!Character.IsAlive) { FinishCharacterLost(); return false; }

            if (characterStunned)
            {
                Log.Add(new CombatLogEntry("pg.fight.effect.stunned", Character.Name));
                EndCharacterAction();
                return false;
            }

            if (EffectProcessor.IsSilenced(Character))
            {
                Log.Add(new CombatLogEntry("pg.fight.effect.silenced", Character.Name));
                return false;
            }

            if (Character.CurrentMana < skill.ManaCost)
            {
                Log.Add(new CombatLogEntry("pg.fight.log.nomana"));
                return false;
            }

            int cooldownRemaining = GetSkillCooldownRemaining(skill.Id);
            if (cooldownRemaining > 0)
            {
                Log.Add(new CombatLogEntry("pg.fight.log.onCooldown", skill.Name, cooldownRemaining));
                return false;
            }

            if (skill.CastTime > 0)
            {
                Phase = CombatPhase.Casting;
                TurnsUntilActionExecutes = skill.CastTime;

                _pendingAction = () =>
                {
                    ExecuteSkill(skill);
                    RecoveryTurnsRemaining = skill.RecoveryTime;
                };

                Log.Add(new CombatLogEntry("pg.fight.log.beginCast", Character.Name, skill.Name));
            }
            else
            {
                ExecuteSkill(skill);
                RecoveryTurnsRemaining = skill.RecoveryTime;
                EndCharacterAction();
            }

            return true;
        }

        /// <summary>Turns until <see cref="Character"/> may use an item again (0 = now).</summary>
        public int ItemCooldownRemaining => GetSkillCooldownRemaining(ConsumableItem.CombatCooldownKey);

        /// <summary>
        /// Use a consumable item from <see cref="Character"/>'s inventory in combat (v0.3): free - the
        /// character keeps their turn and acts afterwards - but it starts
        /// <see cref="ConsumableItem.CombatCooldown"/>, counted like a skill cooldown. Consumes one
        /// unit of the item's stack.
        /// </summary>
        /// <returns>false (nothing used) if <paramref name="item"/> isn't in the character's
        /// inventory, it isn't their turn, they're stunned or the item cooldown is running.</returns>
        public bool CharacterUseItem(ConsumableItem item)
        {
            if (Phase != CombatPhase.CharacterTurn) return false;
            if (!Character.Inventory.Items.Contains(item)) return false;

            if (!item.MeetsLevel(Character))
            {
                Log.Add(new CombatLogEntry("pg.fight.log.itemLevel", item.RequiredLevel));
                return false;
            }

            if (EffectProcessor.IsStunned(Character))
            {
                Log.Add(new CombatLogEntry("pg.fight.log.itemStunned", Character.Name));
                return false;
            }

            int cooldown = ItemCooldownRemaining;
            if (cooldown > 0)
            {
                Log.Add(new CombatLogEntry("pg.fight.log.itemCooldown", cooldown));
                return false;
            }

            item.Use(Character);
            Character.Inventory.ConsumeOne(item);
            _skillCooldowns[ConsumableItem.CombatCooldownKey] = ConsumableItem.CombatCooldown + 1;
            Log.Add(new CombatLogEntry("pg.fight.log.usedItem", Character.Name, item.Name));
            return true;
        }

        public void Tick() // advances time by 1 "round"
        {
            if (Phase == CombatPhase.Finished) return;

            // casting countdown
            if (Phase == CombatPhase.Casting)
            {
                TurnsUntilActionExecutes--;
                if (TurnsUntilActionExecutes <= 0)
                {
                    _pendingAction?.Invoke();
                    _pendingAction = null;
                    TickSkillCooldowns();

                    if (Enemy.IsAlive) EnemyTurn();
                    else FinishCharacterWon();
                }
                return;
            }

            // recovery countdown
            if (Phase == CombatPhase.Recovery)
            {
                RecoveryTurnsRemaining--;
                if (RecoveryTurnsRemaining <= 0)
                    Phase = CombatPhase.CharacterTurn;
                else
                    EnemyTurn();
            }

        }

        private void ExecuteSkill(Skill skill)
        {
            Character.SpendMana(skill.ManaCost);
            if (skill.Cooldown > 0) _skillCooldowns[skill.Id] = skill.Cooldown + 1;
            SkillLevelingService.GrantUsage(Character, skill.Id);

            // In solo encounters AllAllies and SingleAlly both resolve to the character themselves.
            var primaryTarget = (skill.Target == SkillTarget.Self
                              || skill.Target == SkillTarget.SingleAlly
                              || skill.Target == SkillTarget.AllAllies)
                ? (Myria.Lib.Core.Entities.CombatEntity)Character
                : Enemy;

            int damageDealt = 0;
            bool missed = false;   // a skill that misses doesn't put its effects on the enemy

            switch (skill.Target)
            {
                case SkillTarget.Self:
                case SkillTarget.SingleAlly:
                case SkillTarget.AllAllies:
                    ExecuteSkillOnSelf(skill);
                    break;

                case SkillTarget.AllEnemies:
                case SkillTarget.SingleEnemy:
                default:
                    damageDealt = ExecuteSkillOnEnemy(skill, Enemy, out missed);
                    break;
            }

            // Apply data-driven effects.
            foreach (var entry in skill.Effects)
            {
                var effectHost = entry.ApplyTo == EffectTarget.Caster || entry.ApplyTo == EffectTarget.AllAllies
                    ? (Myria.Lib.Core.Entities.CombatEntity)Character
                    : primaryTarget;

                var effect = EffectFactory.CreateEffect(entry.EffectId, skill);
                if (effect == null) continue;
                bool drains = effect.Type is EffectType.LifeSteal or EffectType.ManaSiphon;
                if (missed && !drains && effectHost == Enemy) continue;

                if (effect.Type == EffectType.LifeSteal)
                {
                    int healAmount = Math.Max(1, (int)(damageDealt * effect.Magnitude));
                    Character.Heal(healAmount);
                    Log.Add(new CombatLogEntry("pg.fight.effect.lifesteal", Character.Name, healAmount));
                }
                else if (effect.Type == EffectType.ManaSiphon)
                {
                    int manaAmount = Math.Max(1, (int)(damageDealt * effect.Magnitude));
                    Character.RestoreMana(manaAmount);
                    Log.Add(new CombatLogEntry("pg.fight.effect.manasiphon", Character.Name, manaAmount));
                }
                else
                {
                    EffectProcessor.Apply(effectHost, effect);
                    Log.Add(new CombatLogEntry("pg.fight.effect.applied", effect.Name, effectHost.Name));
                }
            }

            // Optional code-defined effect hook.
            skill.Effect?.Invoke(Character, Enemy);
        }

        private void ExecuteSkillOnSelf(Skill skill)
        {
            if (Myria.Lib.Core.Entities.Characters.LastingBuff.From(skill, Character.Name) is { } lasting)
            {
                Character.ApplyLastingBuff(lasting);
                Log.Add(new CombatLogEntry("pg.fight.log.lastingBuff", Character.Name, Character.Name, skill.Name, skill.LastingBuff!.DurationMinutes));
            }
            if (skill.IsHealing)
            {
                int heal = CombatSystem.SkillHeal(Character, skill);
                int healed = Math.Min(heal, Character.MaxHealth - Character.CurrentHealth);
                Character.Heal(healed);
                Log.Add(new CombatLogEntry("pg.fight.log.heal", Character.Name, healed));
            }
            // Non-healing Self/Ally/AllAllies skills rely entirely on their Effects entries.
        }

        private int ExecuteSkillOnEnemy(Skill skill, ICombatant target, out bool missed)
        {
            missed = false;
            if (skill.IsHealing) return 0;

            // v0.3: one rule for attacks and skills in solo, group and PvP fights - skills can miss and crit.
            var (dmg, isCrit) = CombatSystem.SkillStrike(Character, skill, target);
            if (dmg <= 0)
            {
                missed = true;
                Log.Add(new CombatLogEntry("pg.fight.log.skillMiss", Character.Name, skill.Name));
                return 0;
            }
            target.TakeDamage(dmg);
            Log.Add(new CombatLogEntry(isCrit ? "pg.fight.log.skillCrit" : "pg.fight.log.skillHit", Character.Name, skill.Name, dmg));
            return dmg;
        }

        /// <summary>Decrements every active per-skill cooldown by one turn, removing any that
        /// reach zero. Called exactly once per completed player action (see ExecuteSkill's remark
        /// on why cooldowns are stored as Cooldown+1) - NOT from Tick(), since GameHub's multiplayer
        /// combat path never calls Tick() at all (only Myria.Console's combat loop does), so
        /// anything relying on Tick() to advance would never decrement there.</summary>
        private void TickSkillCooldowns()
        {
            if (_skillCooldowns.Count == 0) return;
            foreach (var key in _skillCooldowns.Keys.ToList())
            {
                if (--_skillCooldowns[key] <= 0)
                    _skillCooldowns.Remove(key);
            }
        }

        private void EndCharacterAction()
        {
            TickSkillCooldowns();

            if (!Enemy.IsAlive)
            {
                FinishCharacterWon();
                return;
            }

            if (RecoveryTurnsRemaining > 0)
            {
                Phase = CombatPhase.Recovery;
                EnemyTurn();
                return;
            }

            EnemyTurn();
        }

        private void EnemyTurn()
        {
            if (!Enemy.IsAlive) { FinishCharacterWon(); return; }
            if (!Character.IsAlive) { FinishCharacterLost(); return; }

            bool enemyStunned = EffectProcessor.IsStunned(Enemy);
            foreach (var entry in EffectProcessor.Tick(Enemy))
                Log.Add(entry);

            if (!Enemy.IsAlive) { FinishCharacterWon(); return; }

            if (enemyStunned)
            {
                Log.Add(new CombatLogEntry("pg.fight.effect.stunned", Enemy.Name));
                Phase = (RecoveryTurnsRemaining > 0) ? CombatPhase.Recovery : CombatPhase.CharacterTurn;
                return;
            }

            int dmg = CombatSystem.CalculateDamage(Enemy, Character);
            if (dmg <= 0)
                Log.Add(new CombatLogEntry("pg.fight.log.enemyMiss", Enemy.Name));
            else
            {
                Character.ApplyDamage(dmg);
                Log.Add(new CombatLogEntry("pg.fight.log.enemyHit", Enemy.Name, dmg));
            }

            if (!Character.IsAlive)
            {
                // Solo encounters have no allies, so resurrection cannot trigger for the player.
                FinishCharacterLost();
            }
            else
            {
                Phase = (RecoveryTurnsRemaining > 0) ? CombatPhase.Recovery : CombatPhase.CharacterTurn;
            }
        }
        public Dictionary<string, int> GetDropNames()
        {
            return _dropnumbers;
        }
        private static long ScaleXp(long baseXp, int playerLevel, int monsterLevel)
        {
            if (playerLevel <= monsterLevel) return baseXp;
            double ratio = (double)monsterLevel / playerLevel;
            return Math.Max(1L, (long)(baseXp * ratio * ratio));
        }

        private void FinishCharacterWon()
        {
            Phase = CombatPhase.Finished;
            // Effects belong to this fight only; they used to carry into the next one.
            Character.ActiveEffects.Clear();
            Enemy.ActiveEffects.Clear();
            long xpGained = ScaleXp(Enemy.Exp, Character.Level, Enemy.Level);
            LastXpGained = xpGained;
            Character.GainXp(xpGained);
            ClassManager.GrantClassXp(Character, xpGained);
            SkillFactory.UpdateSkills(Character);

            MonsterKilled?.Invoke(this, new MonsterKilledEventArgs(Enemy.Id, Enemy));
            GameEvents.FireMonsterKilled(Character, Enemy);

            _drops = LootGenerator.GetLootFor(Enemy);
            _dropnumbers = new();
            foreach (var drop in _drops)
            {
                _dropnumbers.Add(drop.Name, drop.StackSize);
            }
            foreach (var drop in _drops)
            {
                if (drop.StackSize == 0)
                    drop.StackSize = 1;
                if (!Character.Inventory.AddItem(drop, Character))
                    InventoryFull = true;
            }
            DayCycleManager.AddTicks(GameTick.CombatVictory);
            Log.Add(new CombatLogEntry("pg.fight.log.win", Enemy.Name));
        }

        private void FinishCharacterLost()
        {
            Phase = CombatPhase.Finished;
            Character.ActiveEffects.Clear();
            Enemy.ActiveEffects.Clear();
            Log.Add(new CombatLogEntry("pg.fight.log.lose"));
        }

    }

}
