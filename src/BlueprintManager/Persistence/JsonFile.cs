using System;
using System.IO;
using Newtonsoft.Json;
using ILogger = Core.Logging.ILogger;

namespace BlueprintManager.Persistence
{
    /// <summary>
    /// Small JSON file helpers for the mod's own data folder. Never throw: a missing or broken file is
    /// treated as "no data" (with a warning), and a failed write is logged.
    /// </summary>
    internal static class JsonFile
    {
        public static T TryRead<T>(string path, ILogger logger) where T : class
        {
            try
            {
                return File.Exists(path) ? JsonConvert.DeserializeObject<T>(File.ReadAllText(path)) : null;
            }
            catch (Exception e)
            {
                logger.Warning?.Log($"Ignoring unreadable file '{path}': {e.Message}");
                return null;
            }
        }

        /// <summary>Writes atomically: temporary file, then replace.</summary>
        public static void Write<T>(string path, T value, ILogger logger)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temporary = path + ".tmp";
                File.WriteAllText(temporary, JsonConvert.SerializeObject(value, Formatting.Indented));
                if (File.Exists(path))
                {
                    File.Replace(temporary, path, null);
                }
                else
                {
                    File.Move(temporary, path);
                }
            }
            catch (Exception e)
            {
                logger.Warning?.Log($"Could not write '{path}': {e.Message}");
            }
        }
    }
}
