namespace Myria.Lib.Core.Utils
{
    /// <summary>
    /// Writes a file so that it is either fully replaced or left untouched: the content goes to a
    /// temporary file next to it first, which then replaces the target in one move. A plain
    /// File.WriteAllText that is interrupted (crash, power loss, killed process) leaves a truncated
    /// file - for a save that meant a lost character, for gameStatus.json a game that no longer started.
    /// </summary>
    public static class AtomicFile
    {
        public static void WriteAllText(string path, string contents)
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            // Unique per write, so two writers never share (and corrupt) one temporary file.
            var tmp = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(tmp, contents);
                File.Move(tmp, path, overwrite: true);
            }
            catch
            {
                try { File.Delete(tmp); } catch { /* best effort */ }
                throw;
            }
        }
    }
}
