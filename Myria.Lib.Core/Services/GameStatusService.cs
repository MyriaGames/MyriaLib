using System.Text.Json;
using Myria.Lib.Core.Systems;

namespace Myria.Lib.Core.Services
{
    public static class GameStatusService
    {
        private static string path = Path.Combine("Data/common", "gameStatus.json");

        public static GameStatus Load()
        {
            if (!File.Exists(path))
                return new GameStatus { LastSavedAt = DateTime.Now };

            // A damaged file (e.g. cut off by a crash mid-write, before writes were atomic) used to
            // throw here on every start - the game could not be launched until it was deleted by hand.
            try
            {
                var json = File.ReadAllText(path);
                return JsonSerializer.Deserialize<GameStatus>(json) ?? new GameStatus { LastSavedAt = DateTime.Now };
            }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
                return new GameStatus { LastSavedAt = DateTime.Now };
            }
        }

        public static void Save(GameStatus status)
        {
            var json = JsonSerializer.Serialize(status, new JsonSerializerOptions { WriteIndented = true });
            Myria.Lib.Core.Utils.AtomicFile.WriteAllText(path, json);
        }

    }

}
