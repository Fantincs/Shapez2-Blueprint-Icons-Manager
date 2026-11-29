using BlueprintManager.Persistence;
using ILogger = Core.Logging.ILogger;

namespace BlueprintManager.Icons
{
    /// <summary>
    /// Reads and writes the copied icon set (<c>clipboard.json</c>) as the game's own serialized form:
    /// four strings like <c>"icon:Number4"</c>, <c>"shape:RuRuRuRu"</c>, <c>"icon:Empty"</c> or <c>null</c>.
    /// </summary>
    internal sealed class IconSetStore
    {
        private const int FormatVersion = 1;

        private readonly string _path;
        private readonly ILogger _logger;

        public IconSetStore(string path, ILogger logger)
        {
            _path = path;
            _logger = logger;
        }

        /// <summary>Returns the saved slots, or null if nothing valid was saved.</summary>
        public string[] TryLoad()
        {
            var file = JsonFile.TryRead<StoredIconSet>(_path, _logger);
            if (file != null && (file.Slots == null || file.Slots.Length == 0))
            {
                _logger.Warning?.Log($"Ignoring empty copied icon set in '{_path}'.");
                return null;
            }

            return file?.Slots;
        }

        public void Save(string[] slots)
        {
            JsonFile.Write(_path, new StoredIconSet { Version = FormatVersion, Slots = slots }, _logger);
        }

        private sealed class StoredIconSet
        {
            public int Version { get; set; }

            public string[] Slots { get; set; }
        }
    }
}
