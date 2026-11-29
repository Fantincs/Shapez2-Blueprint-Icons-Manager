using System.Linq;
using BlueprintManager.Persistence;
using ILogger = Core.Logging.ILogger;

namespace BlueprintManager.History
{
    /// <summary>
    /// Persists <see cref="RecentIconHistory"/> to <c>recent-icons.json</c>.
    /// Written on every change, because the game never calls <c>IMod.Dispose()</c> on exit.
    /// </summary>
    internal static class RecentIconStore
    {
        private const int FormatVersion = 1;

        public static RecentIconHistory Load(string path, int capacity, ILogger logger)
        {
            var file = JsonFile.TryRead<StoredHistory>(path, logger);
            var history = new RecentIconHistory(capacity, file?.Items);
            history.Changed += () => JsonFile.Write(path, new StoredHistory { Version = FormatVersion, Items = history.Items.ToArray() }, logger);
            return history;
        }

        private sealed class StoredHistory
        {
            public int Version { get; set; }

            public string[] Items { get; set; }
        }
    }
}
