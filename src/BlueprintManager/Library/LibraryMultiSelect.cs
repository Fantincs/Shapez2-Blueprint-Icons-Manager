using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Core.Dependency;
using Core.Localization;
using MonoMod.RuntimeDetour;
using ShapezShifter.SharpDetour;
using ShapezShifter.Textures;
using UnityEngine;
using ILogger = Core.Logging.ILogger;
using Object = UnityEngine.Object;

namespace BlueprintManager.Library
{
    /// <summary>
    /// P3: multi-select in the blueprint library (decision D12). Every row always shows a checkbox; clicking it, or
    /// Ctrl+clicking the row, ticks the entry instead of the game's action (placement / opening the folder). Dragging a
    /// ticked entry onto a folder also moves every other ticked entry there, through the game's own
    /// <see cref="IBlueprintLibrary.TryMoveEntry"/>. A plain click keeps the game's behaviour. Nothing is ever deleted.
    /// </summary>
    internal sealed class LibraryMultiSelect
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private static readonly FieldInfo DependencyResolverField = typeof(HUDComponent).GetField("DependencyResolver", Private);
        private static readonly MethodInfo RowClickMethod = typeof(HUDBlueprintLibraryNavEntry).GetMethod("OnButtonClicked", Private);
        private static readonly MethodInfo RefreshRowsMethod = typeof(HUDBlueprintLibraryFolderNavigator).GetMethod("RefreshChildList", Private);

        // Plain MonoMod hooks (decision A8): both methods are private, and Ctrl+click must be able to skip the original
        // (start placement), which a Shapez Shifter prefix cannot do.
        private delegate void RowClickFn(HUDBlueprintLibraryNavEntry self);
        private delegate void RowClickHookFn(RowClickFn orig, HUDBlueprintLibraryNavEntry self);
        private delegate void RefreshRowsFn(HUDBlueprintLibraryFolderNavigator self);
        private delegate void RefreshRowsHookFn(RefreshRowsFn orig, HUDBlueprintLibraryFolderNavigator self);

        private readonly LibrarySelection<IBlueprintLibraryEntry> _selection = new LibrarySelection<IBlueprintLibraryEntry>();
        private readonly List<RowCheckbox> _checkboxes = new List<RowCheckbox>();
        private readonly ILogger _logger;

        private IBlueprintLibrary _blueprintLibrary;
        private IHUDDialogStack _dialogStack;
        private Sprite _checkboxOff;
        private Sprite _checkboxOn;
        private MonoBehaviour _runner;
        private bool _ready;

        public LibraryMultiSelect(ILogger logger)
        {
            _logger = logger;
            _selection.Changed += RefreshVisuals;
            _selection.SetActive(true); // always on: ticking is available at any time
        }

        public IEnumerable<IDisposable> InstallHooks()
        {
            if (RowClickMethod == null || RefreshRowsMethod == null)
            {
                _logger.Warning?.Log("Blueprint library internals changed; multi-select disabled.");
                yield break;
            }

            yield return DetourHelper.CreatePostfixHook<HUDBlueprintLibrary>(library => library.Run(), Attach);
            yield return new Hook(RowClickMethod, (RowClickHookFn)OnRowClicked);
            yield return new Hook(RefreshRowsMethod, (RefreshRowsHookFn)OnRowsRefreshed);
        }

        private static bool IsCtrlHeld()
        {
            return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        }

        private void OnRowClicked(RowClickFn orig, HUDBlueprintLibraryNavEntry row)
        {
            // Ctrl+click ticks the entry; the game's action (placement, opening the folder) does not run.
            if (_ready && row.Entry != null && IsCtrlHeld())
            {
                _selection.Toggle(row.Entry);
                return;
            }

            orig(row);
        }

        private void OnRowsRefreshed(RefreshRowsFn orig, HUDBlueprintLibraryFolderNavigator navigator)
        {
            orig(navigator);
            if (!_ready)
            {
                return;
            }

            try
            {
                AttachCheckboxes(navigator);
            }
            catch (Exception e)
            {
                _logger.Warning?.Log($"Could not add library checkboxes: {e}");
            }
        }

        private void Attach(HUDBlueprintLibrary library)
        {
            if (_ready)
            {
                return;
            }

            try
            {
                var resolver = (IDependencyResolver)DependencyResolverField.GetValue(library);
                _blueprintLibrary = resolver.Resolve<IBlueprintLibrary>();
                _dialogStack = resolver.Resolve<IHUDDialogStack>();
                _checkboxOff = LoadSprite("CheckboxOff.png");
                _checkboxOn = LoadSprite("CheckboxOn.png");
                if (_checkboxOff == null || _checkboxOn == null)
                {
                    _logger.Warning?.Log("Blueprint library multi-select unavailable (checkbox images missing).");
                    return;
                }

                var navigators = library.GetComponentsInChildren<HUDBlueprintLibraryFolderNavigator>(true);
                foreach (HUDBlueprintLibraryFolderNavigator navigator in navigators)
                {
                    navigator.OnMoveRequested.Register(OnMoveRequested);
                }

                _blueprintLibrary.OnFullyRefreshed.Register(_selection.Clear); // entries are rebuilt: old ticks are stale
                library.gameObject.AddComponent<LibraryCloseWatcher>().Init(_selection.Clear);
                // Moves keep running if the library closes meanwhile: their coroutine lives on its own object.
                var runner = new GameObject("BlueprintManager.LibraryMoveRunner");
                Object.DontDestroyOnLoad(runner);
                _runner = runner.AddComponent<MoveRunner>();
                _ready = true;
                foreach (HUDBlueprintLibraryFolderNavigator navigator in navigators)
                {
                    AttachCheckboxes(navigator);
                }

                _logger.Info?.Log($"Blueprint library multi-select ready ({navigators.Length} columns).");
            }
            catch (Exception e)
            {
                _logger.Warning?.Log($"Could not set up blueprint library multi-select: {e}");
            }
        }

        private void AttachCheckboxes(HUDBlueprintLibraryFolderNavigator navigator)
        {
            foreach (HUDBlueprintLibraryNavEntry row in navigator.GetComponentsInChildren<HUDBlueprintLibraryNavEntry>(true))
            {
                Transform existing = row.transform.Find(RowCheckbox.ObjectName);
                RowCheckbox checkbox = existing != null ? existing.GetComponent<RowCheckbox>() : null;
                if (checkbox == null)
                {
                    checkbox = RowCheckbox.Attach(row, _checkboxOff, _checkboxOn, r => _selection.Toggle(r.Entry));
                    _checkboxes.Add(checkbox);
                }

                if (row.Entry != null)
                {
                    checkbox.Refresh(_selection.Contains(row.Entry));
                }
            }
        }

        private void RefreshVisuals()
        {
            if (!_ready)
            {
                return;
            }

            _checkboxes.RemoveAll(c => c == null); // rows destroyed by the game
            foreach (RowCheckbox checkbox in _checkboxes)
            {
                if (checkbox.Row != null && checkbox.Row.Entry != null)
                {
                    checkbox.Refresh(_selection.Contains(checkbox.Row.Entry));
                }
            }
        }

        /// <summary>The game just moved <paramref name="dragged"/> into <paramref name="folder"/>: move the other ticked entries too.</summary>
        private void OnMoveRequested(IBlueprintLibraryEntry dragged, BlueprintLibraryFolder folder)
        {
            if (!_ready || folder == null)
            {
                return;
            }

            List<IBlueprintLibraryEntry> companions = _selection.CompanionsOf(dragged, folder);
            if (companions.Count == 0)
            {
                return;
            }

            // Each move re-exports and rewrites the blueprint file (game's TryMoveEntry): one per frame keeps the UI responsive.
            _selection.Clear(); // moved blueprints become new library entries: the old ticks no longer match anything
            _runner.StartCoroutine(MoveOnePerFrame(companions, folder));
        }

        private IEnumerator MoveOnePerFrame(List<IBlueprintLibraryEntry> entries, BlueprintLibraryFolder folder)
        {
            int failed = 0;
            foreach (IBlueprintLibraryEntry entry in entries)
            {
                yield return null;
                try
                {
                    if (!_blueprintLibrary.TryMoveEntry(entry, folder))
                    {
                        failed++;
                    }
                }
                catch (Exception e)
                {
                    failed++;
                    _logger.Warning?.Log($"Moving '{entry.Title}' failed: {e.Message}");
                }
            }

            _logger.Info?.Log($"Multi-select: moved {entries.Count - failed + 1} entr(ies) to '{folder.Title}' ({failed} failed).");
            if (failed > 0)
            {
                ShowMoveFailed();
            }
        }

#pragma warning disable CS0618 // Globals.Resources is marked obsolete by the game, but holds its simple info dialog prefab.
        private void ShowMoveFailed()
        {
            _dialogStack.Show(Globals.Resources.UIDialogSimpleInfoPrefab).Init(
                "blueprint-library.dialog-parent-change-failed.title".T(),
                "blueprint-library.dialog-parent-change-failed.description".T());
        }
#pragma warning restore CS0618

        private Sprite LoadSprite(string fileName)
        {
            string path = Path.Combine(Path.GetDirectoryName(typeof(LibraryMultiSelect).Assembly.Location) ?? ".", "Resources", fileName);
            try
            {
                Sprite sprite = FileTextureLoader.LoadTextureAsSprite(path, out Texture2D texture);
                texture.name = sprite.name = "BlueprintManager." + Path.GetFileNameWithoutExtension(fileName);
                return sprite;
            }
            catch (Exception e)
            {
                _logger.Warning?.Log($"Could not load '{path}': {e.Message}");
                return null;
            }
        }

        private sealed class MoveRunner : MonoBehaviour
        {
        }

        /// <summary>Forgets the ticks when the library closes (the game deactivates its object after the hide animation).</summary>
        private sealed class LibraryCloseWatcher : MonoBehaviour
        {
            private Action _onClosed;

            public void Init(Action onClosed) => _onClosed = onClosed;

            private void OnDisable() => _onClosed?.Invoke();
        }
    }
}
