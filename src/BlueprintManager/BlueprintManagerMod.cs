using System;
using System.Collections.Generic;
using System.IO;
using BlueprintManager.History;
using BlueprintManager.Icons;
using BlueprintManager.UI;
using JetBrains.Annotations;
using UnityEngine;
using ILogger = Core.Logging.ILogger;

namespace BlueprintManager
{
    /// <summary>
    /// Mod entry point. The game instantiates it with its logger. Every hook is registered in
    /// <see cref="_hooks"/> and released in <see cref="Dispose"/> (note: the game does not call Dispose on exit,
    /// so nothing important may be deferred to it).
    /// </summary>
    [UsedImplicitly]
    public sealed class BlueprintManagerMod : IMod
    {
        private const string DataFolderName = "BlueprintManager";
        private const int HistoryCapacity = 19; // One full row of the icon chooser.

        private readonly ILogger _logger;
        private readonly List<IDisposable> _hooks = new List<IDisposable>();

        public BlueprintManagerMod(ILogger logger)
        {
            _logger = logger;
            try
            {
                string dataFolder = Path.Combine(Application.persistentDataPath, DataFolderName);
                var clipboard = new IconSetClipboard(new IconSetStore(Path.Combine(dataFolder, "clipboard.json"), logger));
                RecentIconHistory history = RecentIconStore.Load(Path.Combine(dataFolder, "recent-icons.json"), HistoryCapacity, logger);
                _hooks.AddRange(new IconConfiguratorButtons(clipboard, history, logger).InstallHooks());
                _hooks.AddRange(new RecentIconsSection(history, logger).InstallHooks());
                _hooks.AddRange(new IconCategoryTabs(logger).InstallHooks());
                _hooks.AddRange(new Library.LibraryMultiSelect(logger).InstallHooks());
            }
            catch
            {
                Dispose();
                throw;
            }

            _logger.Info?.Log($"Blueprint Manager initialized ({_hooks.Count} hooks).");
        }

        public void Dispose()
        {
            for (int i = _hooks.Count - 1; i >= 0; i--)
            {
                try
                {
                    _hooks[i].Dispose();
                }
                catch (Exception e)
                {
                    _logger.Warning?.Log($"Failed to dispose hook: {e}");
                }
            }

            _hooks.Clear();
        }
    }
}
