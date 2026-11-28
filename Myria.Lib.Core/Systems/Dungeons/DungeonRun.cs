using Myria.Lib.Core.Entities.Maps;
using Myria.Lib.Core.Entities.Monsters;
using Myria.Lib.Core.Services;
using Myria.Lib.Core.Services.Regestries;

namespace Myria.Lib.Core.Systems.Dungeons
{
    /// <summary>Dungeon tuning (v0.3). Placeholders, like the other v0.3 rule sets.</summary>
    public static class DungeonRules
    {
        /// <summary>Most monsters of a room's pack one fight takes on: solo 2, one more per extra fighter,
        /// at most 5 (see <see cref="PackPerFight"/>). A bigger pack takes several fights.</summary>
        public const int SoloPackPerFight  = 2;
        public const int PartyPackPerFight = 5;

        /// <summary>Pack size for a normal dungeon room with no <see cref="Room.DungeonPack"/>.</summary>
        public const int DefaultPackSize = 3;

        /// <summary>
        /// Monsters per fight for <paramref name="fighters"/> players (v0.3): one more than there are
        /// fighters, from 2 solo up to 5. Every party fight used to take 5, so a duo fought four or five
        /// monsters at once and did worse than a player alone, who fights them two at a time.
        /// </summary>
        public static int PackPerFight(int fighters) => Math.Clamp(fighters + 1, SoloPackPerFight, PartyPackPerFight);

        /// <summary>
        /// Party scaling (v0.3): packs are sized for one player, so without it a group steamrolled
        /// them - a 4-5 player group with two healers cleared the Grotto every time using a handful
        /// of potions. Monster HP grows linearly per extra member; their damage grows with the square
        /// of it, so big healer-backed groups still have to work. v0.3 retune (with fights sized to the
        /// party, see <see cref="PackPerFight"/>): +12% HP per member and no extra damage. Rooms hold
        /// 2-4 monsters, so from 3 players on a group already fights the whole room; any extra scaling
        /// only added load on the healers, and with one Cleric every extra member made a dungeon harder
        /// (sims: Aerie 3/4/5 players 57/21/3%). Now larger groups do as well or better. Each dungeon's own
        /// difficulty is in its data (<see cref="Dungeon.HealthScale"/>), tuned with full-run simulations.
        /// </summary>
        public static float PartyHealthPerMember { get; set; } = 0.12f;
        public static float PartyDamagePerMemberSquared { get; set; } = 0f;

        /// <summary>
        /// Solo runs (v0.3): a player alone faces monsters with this much more max HP and damage, in every
        /// dungeon (each dungeon adds its own, <see cref="Dungeon.SoloHealthScale"/>). Dungeons are meant
        /// for groups; alone only a few classes - with the best gear - should get through, and barely.
        /// </summary>
        public static float SoloHealthScale { get; set; } = 1f;
        public static float SoloDamageScale { get; set; } = 1f;

        public static float PartyHealthScale(int partySize) =>
            partySize <= 1 ? SoloHealthScale : 1f + PartyHealthPerMember * (partySize - 1);

        public static float PartyDamageScale(int partySize)
        {
            if (partySize <= 1) return SoloDamageScale;
            int extra = partySize - 1;
            return 1f + PartyDamagePerMemberSquared * extra * extra;
        }

        /// <summary>
        /// Level scaling (v0.3): monsters level up with the party inside the dungeon's band - their
        /// STR, END, INT, SPR and base HP are multiplied by (party level / <see cref="Dungeon.MinLevel"/>)
        /// to this power, the party level held to the band, so past <see cref="Dungeon.MaxLevel"/> they
        /// stop growing. A character's stats grow about in proportion to its level, so at 1 a dungeon
        /// stays about as hard across its band and only better gear makes it easier. (Scaling only HP and
        /// damage fell behind: the party's attack also outgrew the monsters' defense.) Without it each
        /// dungeon went from a wipe at the bottom of its band to a stroll at the top.
        /// </summary>
        public static float LevelStatExponent { get; set; } = 1f;

        /// <summary>The level part of the multiplier <see cref="ScaleForLevel"/> applies in <paramref name="dungeon"/>.</summary>
        public static float LevelStatScale(Dungeon? dungeon, int partyLevel) =>
            MathF.Pow(LevelRatio(dungeon, partyLevel), dungeon is { LevelExponent: > 0 } d ? d.LevelExponent : LevelStatExponent);

        /// <summary>The whole stat multiplier for <paramref name="dungeon"/>'s monsters: level scaling x
        /// the dungeon's own <see cref="Dungeon.StatScale"/>.</summary>
        public static float StatScale(Dungeon? dungeon, int partyLevel) =>
            LevelStatScale(dungeon, partyLevel) * (dungeon?.StatScale ?? 1f);

        /// <summary>Levels <paramref name="monster"/> (a fresh instance) up by <paramref name="factor"/>: its
        /// STR, END, INT, SPR and base HP. DEX stays - it decides hit and dodge chances, not power.</summary>
        public static void ScaleForLevel(Monster monster, float factor)
        {
            if (factor == 1f) return;
            foreach (var stat in new[] { "STR", "END", "INT", "SPR" })
                monster.Stats.SetBase(stat, (int)Math.Round(monster.Stats.GetBase(stat) * factor));
            monster.Stats.BaseHealth = (int)Math.Round(monster.Stats.BaseHealth * factor);
        }

        /// <summary>The party's level relative to the bottom of <paramref name="dungeon"/>'s band (1 = at the
        /// bottom or below, 1.5 = half again as high), held to the band; 1 without a band.</summary>
        public static float LevelRatio(Dungeon? dungeon, int partyLevel) =>
            dungeon is { MinLevel: > 0 } d
                ? Math.Clamp(partyLevel, d.MinLevel, Math.Max(d.MinLevel, d.MaxLevel)) / (float)d.MinLevel
                : 1f;

        /// <summary>Monster max-HP multiplier in <paramref name="dungeon"/>: party size x the dungeon's own
        /// (level scaling works on the stats, see <see cref="ScaleForLevel"/>).</summary>
        public static float HealthScale(Dungeon? dungeon, int partySize) =>
            PartyHealthScale(partySize) * (dungeon?.HealthScale ?? 1f)
            * (partySize <= 1 ? dungeon?.SoloHealthScale ?? 1f : 1f);

        /// <summary>Monster damage multiplier in <paramref name="dungeon"/>: party size x the dungeon's own.</summary>
        public static float DamageScale(Dungeon? dungeon, int partySize) =>
            PartyDamageScale(partySize) * (dungeon?.DamageScale ?? 1f)
            * (partySize <= 1 ? dungeon?.SoloDamageScale ?? 1f : 1f);

        /// <summary>The level a party counts as for level scaling: its members' average, rounded up.</summary>
        public static int PartyLevel(IEnumerable<int> memberLevels)
        {
            var levels = memberLevels.ToList();
            return levels.Count == 0 ? 0 : (int)Math.Ceiling(levels.Average());
        }

        /// <summary>The dungeon a room belongs to, or null for any non-dungeon room.</summary>
        public static string? DungeonIdOf(Room? room) =>
            room is { IsDungeonRoom: true } ? DungeonRegistry.GetDungeonByRoom(room)?.Id : null;
    }

    /// <summary>
    /// One party's (or solo player's) copy of a dungeon (v0.3): which monsters are still alive in
    /// each room and which rooms are cleared. A room's pack is rolled the first time it's looked
    /// at, so entering decides what's there; it's fought in one or more pack fights (see
    /// <see cref="DungeonRules"/>), and the room counts as cleared once the pack is dead.
    /// <para>
    /// Movement: you go deeper only from a cleared room (or from outside, through the entrance);
    /// from a room still holding monsters you can only fall back - to a cleared room or out.
    /// The server keeps one per party/player and drops it when everyone has left; offline clients
    /// keep one locally. Thread-safe (party members act on the same run).
    /// </para>
    /// </summary>
    public class DungeonRun
    {
        private readonly object _sync = new();
        private readonly Dictionary<int, List<Monster>> _remaining = new();
        private readonly List<(List<Monster> Monsters, Func<bool> IsActive)> _engaged = new();

        public string DungeonId { get; }

        /// <summary>How many players this run is for (party scaling). A room's pack takes the size it
        /// has when the pack is rolled - the first time the room is looked at.</summary>
        public int PartySize { get; set; } = 1;

        /// <summary>The party's level for level scaling (see <see cref="DungeonRules.PartyLevel"/>); like
        /// <see cref="PartySize"/>, a room's pack takes the value it has when the pack is rolled.</summary>
        public int PartyLevel { get; set; }

        public DungeonRun(string dungeonId) => DungeonId = dungeonId;

        /// <summary>Monsters still alive in <paramref name="room"/> (rolls its pack on first look).</summary>
        public IReadOnlyList<Monster> Remaining(Room room)
        {
            lock (_sync) return RemainingLocked(room).ToList();
        }

        public bool IsCleared(Room room)
        {
            lock (_sync) return RemainingLocked(room).Count == 0;
        }

        /// <summary>Rooms of this run already cleared (only rooms that were entered count).</summary>
        public IReadOnlyList<int> ClearedRoomIds
        {
            get { lock (_sync) return _remaining.Where(kv => kv.Value.Count == 0).Select(kv => kv.Key).ToList(); }
        }

        /// <summary>
        /// The next pack to fight in <paramref name="room"/>: up to <paramref name="max"/> live monsters
        /// not already in another running fight. <paramref name="isActive"/> says whether that fight
        /// is still going; until it isn't, its monsters aren't handed out again. Empty if nothing's left
        /// (or everything left is already being fought).
        /// </summary>
        public List<Monster> NextPack(Room room, int max, Func<bool> isActive)
        {
            lock (_sync)
            {
                _engaged.RemoveAll(e => !e.IsActive());
                var busy = _engaged.SelectMany(e => e.Monsters).ToHashSet(ReferenceEqualityComparer.Instance);
                var pack = RemainingLocked(room).Where(m => !busy.Contains(m)).Take(max).ToList();
                if (pack.Count > 0) _engaged.Add((pack, isActive));
                return pack;
            }
        }

        /// <summary>A monster of this run died (by instance - two of the same type are two monsters).</summary>
        public void RecordKill(int roomId, Monster monster)
        {
            lock (_sync)
                if (_remaining.TryGetValue(roomId, out var list))
                    list.RemoveAll(m => ReferenceEquals(m, monster));
        }

        /// <summary>
        /// Whether a move from <paramref name="from"/> (null: no known previous room) into
        /// <paramref name="to"/> is allowed by this run. Leaving the dungeon is always allowed, and so
        /// is falling back into a cleared room; going into a room still holding monsters needs an
        /// exit from a cleared room - or from outside, which is the entrance.
        /// </summary>
        public bool CanMove(Room? from, Room to)
        {
            if (!to.IsDungeonRoom) return true;
            lock (_sync)
            {
                if (_remaining.TryGetValue(to.Id, out var there) && there.Count == 0) return true;
                return AdjacentFromClear(from, to);
            }
        }

        private bool AdjacentFromClear(Room? from, Room to)
        {
            if (from is null || !from.ExitIds.ContainsValue(to.Id)) return false;
            return !from.IsDungeonRoom || RemainingLocked(from).Count == 0;
        }

        private List<Monster> RemainingLocked(Room room)
        {
            if (!_remaining.TryGetValue(room.Id, out var list))
                _remaining[room.Id] = list = SpawnPack(room, PartySize, PartyLevel);
            return list;
        }

        /// <summary>Fresh instances for a room's pack (see <see cref="Room.DungeonPack"/>), scaled for
        /// <paramref name="partySize"/> players at <paramref name="partyLevel"/> and for the dungeon
        /// itself (see <see cref="DungeonRules.ScaleForLevel"/> and <see cref="DungeonRules.HealthScale"/>).</summary>
        public static List<Monster> SpawnPack(Room room, int partySize = 1, int partyLevel = 0)
        {
            var pack = SpawnUnscaled(room);
            var dungeon = room.IsDungeonRoom ? DungeonRegistry.GetDungeonByRoom(room) : null;
            float level = DungeonRules.StatScale(dungeon, partyLevel);
            float hp = DungeonRules.HealthScale(dungeon, partySize);
            float dmg = DungeonRules.DamageScale(dungeon, partySize);
            if (level != 1f || hp != 1f || dmg != 1f)
                foreach (var m in pack)
                {
                    DungeonRules.ScaleForLevel(m, level);
                    m.HealthScale = hp;
                    m.DamageScale = dmg;
                    m.ResetHealth();
                }
            return pack;
        }

        private static List<Monster> SpawnUnscaled(Room room)
        {
            var pack = new List<Monster>();
            if (!room.IsDungeonRoom || (room.Monsters.Count == 0 && room.DungeonPack.Count == 0)) return pack;

            if (room.DungeonPack.Count > 0)
            {
                foreach (var (id, count) in room.DungeonPack)
                {
                    var template = room.Monsters.FirstOrDefault(m => m.Id == id) ?? MonsterService.GetMonsterById(id);
                    if (template is null) continue;
                    for (int i = 0; i < count; i++) pack.Add(template.Clone());
                }
                return pack;
            }

            if (room.Monsters.Count == 0) return pack;
            if (room.IsBossRoom)
                return room.Monsters.Select(m => m.Clone()).ToList();

            for (int i = 0; i < DungeonRules.DefaultPackSize; i++)
                pack.Add(MonsterService.PickMonsterForFight(room.Monsters, room.EncounterableMonsters).Clone());
            return pack;
        }
    }
}

namespace Myria.Lib.Core.Systems.Dungeons
{
    /// <summary>
    /// The offline (singleplayer) counterpart of the server's per-party dungeon instances: one
    /// local <see cref="DungeonRun"/> for the dungeon the player is in, dropped as soon as they're
    /// anywhere outside it (walked out, or died and woke up at a healer).
    /// </summary>
    public static class LocalDungeonRuns
    {
        private static DungeonRun? _run;

        /// <summary>The run for <paramref name="room"/>'s dungeon (started on first use); null outside dungeons.
        /// <paramref name="playerLevel"/> (when given) sets the level rooms not rolled yet scale to.</summary>
        public static DungeonRun? For(Room? room, int? playerLevel = null)
        {
            var id = DungeonRules.DungeonIdOf(room);
            if (id is null) return null;
            if (_run?.DungeonId != id) _run = new DungeonRun(id);
            if (playerLevel is int lv) _run.PartyLevel = lv;
            return _run;
        }

        /// <summary>Whether moving from <paramref name="from"/> to <paramref name="to"/> is allowed.</summary>
        public static bool CanMove(Room? from, Room to) => For(to)?.CanMove(from, to) ?? true;

        /// <summary>Call with the room the player is in now: outside the run's dungeon, it's dropped.
        /// Inside one, <paramref name="playerLevel"/> (when given) is the level its rooms scale to.</summary>
        public static void NoteLocation(Room? room, int? playerLevel = null)
        {
            if (_run is not null && DungeonRules.DungeonIdOf(room) != _run.DungeonId) _run = null;
            if (playerLevel is not null) For(room, playerLevel);
        }

        public static void Reset() => _run = null;
    }
}
