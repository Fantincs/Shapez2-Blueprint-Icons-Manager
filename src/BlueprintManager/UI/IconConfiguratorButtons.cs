using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BlueprintManager.History;
using BlueprintManager.Icons;
using Core.Dependency;
using Core.Localization;
using ShapezShifter.SharpDetour;
using ShapezShifter.Textures;
using UnityEngine;
using UnityEngine.UI;
using ILogger = Core.Logging.ILogger;
using Object = UnityEngine.Object;

namespace BlueprintManager.UI
{
    /// <summary>
    /// Adds "Copy icons" / "Paste icons" buttons next to the native icon configurator of the blueprint
    /// library edit dialog. The configurator is the same component for blueprints and for
    /// folders edited through Folder Icons, so both are covered without referencing that mod.
    /// Pasting only changes the dialog: the game (or Folder Icons) saves when the user confirms.
    /// </summary>
    internal sealed class IconConfiguratorButtons
    {
        private const string TitleGroupPath = "PanelCenter/MainPanel/Contents/TitleGroup";
        private const string ContainerName = "BlueprintManager.IconButtons";
        private const float ButtonSize = 45f;
        private const float Gap = 12f;
        private const float Spacing = 10f;
        private const float DisabledAlpha = 0.3f;
        private const float FallbackShift = 40f;

        private static readonly FieldInfo DependencyResolverField =
            typeof(HUDComponent).GetField("DependencyResolver", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly IconSetClipboard _clipboard;
        private readonly RecentIconHistory _history;
        private readonly ILogger _logger;
        private Sprite _pasteSprite;
        private bool _warnedMissingLayout;

        public IconConfiguratorButtons(IconSetClipboard clipboard, RecentIconHistory history, ILogger logger)
        {
            _clipboard = clipboard;
            _history = history;
            _logger = logger;
        }

        public IEnumerable<IDisposable> InstallHooks()
        {
            yield return DetourHelper.CreatePostfixHook<HUDEditBlueprintLibraryEntryDialog, IBlueprintLibraryEntry>(
                (dialog, entry) => dialog.InitForExisting(entry),
                (dialog, entry) => Attach(dialog));
            yield return DetourHelper.CreatePostfixHook<HUDEditBlueprintLibraryEntryDialog, string, BlueprintLibraryFolder, BlueprintIcon>(
                (dialog, name, parent, icon) => dialog.InitForNew(name, parent, icon),
                (dialog, name, parent, icon) => Attach(dialog));
            yield return DetourHelper.CreatePostfixHook<HUDEditBlueprintLibraryEntryDialog, string, BlueprintLibraryFolder>(
                (dialog, name, parent) => dialog.InitForNewFolder(name, parent),
                (dialog, name, parent) => Attach(dialog));
        }

        private void Attach(HUDEditBlueprintLibraryEntryDialog dialog)
        {
            try
            {
                Transform titleGroup = dialog.transform.Find(TitleGroupPath);
                var configurator = titleGroup?.Find("IconConfigurator")?.GetComponent<HUDBlueprintIconConfigurator>();
                var nameField = titleGroup?.Find("NameInput") as RectTransform;
                if (configurator == null || nameField == null)
                {
                    WarnMissingLayoutOnce();
                    return;
                }

                IconButtonsView view = configurator.transform.Find(ContainerName)?.GetComponent<IconButtonsView>()
                                       ?? CreateButtons(dialog, configurator, nameField);
                view?.Refresh();
            }
            catch (Exception e)
            {
                _logger.Warning?.Log($"Could not add icon copy/paste buttons: {e}");
            }
        }

        private IconButtonsView CreateButtons(HUDEditBlueprintLibraryEntryDialog dialog, HUDBlueprintIconConfigurator configurator, RectTransform nameField)
        {
            var resolver = DependencyResolverField?.GetValue(dialog) as IDependencyResolver;
            HUDIconButton template = NativeIconButton.FindTemplate(_logger);
            if (resolver == null || template == null)
            {
                _logger.Warning?.Log($"Icon copy/paste buttons unavailable (resolver: {resolver != null}, button template: {template != null}).");
                return null;
            }

            var container = new GameObject(ContainerName, typeof(RectTransform), typeof(VerticalLayoutGroup));
            var rect = (RectTransform)container.transform;
            rect.SetParent(configurator.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(Gap, 0f);
            rect.sizeDelta = new Vector2(ButtonSize, 2 * ButtonSize + Spacing);

            var layout = container.GetComponent<VerticalLayoutGroup>();
            layout.spacing = Spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            try
            {
                HUDIconButton copy = NativeIconButton.Clone(template, rect, "CopyIconsButton", ButtonSize, resolver);
                HUDIconButton paste = NativeIconButton.Clone(template, rect, "PasteIconsButton", ButtonSize, resolver);
                Sprite copySprite = ResolveGameResources(resolver).Icons.CopyToClipboard;
                Configure(copy, copySprite, "blueprint-manager.copy-icons");
                Configure(paste, LoadPasteSprite() ?? copySprite, "blueprint-manager.paste-icons");

                var view = container.AddComponent<IconButtonsView>();
                view.Init(_clipboard, _history, configurator, copy, paste, DisabledAlpha);
                var nameLabel = nameField.parent.Find("LabelName") as RectTransform;
                container.AddComponent<NameFieldShifter>().Init(nameField, nameLabel, ComputeNameFieldShift(configurator, nameField));
                return view;
            }
            catch
            {
                // Never leave a half-built UI behind; the next opening of the dialog will retry.
                Object.Destroy(container);
                throw;
            }
        }

#pragma warning disable CS0618 // GameResources / Globals.Resources are marked obsolete by the game, but are the only source of its icons.
        /// <summary>Prefers the injected resources; <c>Globals.Resources</c> only as a fallback.</summary>
        private static GameResources ResolveGameResources(IDependencyResolver resolver)
        {
            return resolver.TryResolve(out GameResources resources) ? resources : Globals.Resources;
        }
#pragma warning restore CS0618

        private static void Configure(HUDIconButton button, Sprite icon, string translationPrefix)
        {
            button.Icon = icon;
            button.TooltipTitle = $"{translationPrefix}.title".T();
            button.TooltipText = $"{translationPrefix}.description".T();
            button.HasTooltip = true;
            button.HasBadge = false;
        }

        /// <summary>Distance to push the name field so it starts after our buttons, from anchor offsets (layout-independent).</summary>
        private float ComputeNameFieldShift(HUDBlueprintIconConfigurator configurator, RectTransform nameField)
        {
            var config = (RectTransform)configurator.transform;
            bool leftAnchored = Mathf.Approximately(config.anchorMax.x, 0f) && Mathf.Approximately(nameField.anchorMin.x, 0f);
            if (!leftAnchored)
            {
                _logger.Debug?.Log($"Unexpected anchors (configurator max {config.anchorMax}, name min {nameField.anchorMin}); using fallback shift.");
                return FallbackShift;
            }

            float configuratorRight = config.offsetMax.x;
            float desiredNameLeft = configuratorRight + Gap + ButtonSize + Gap;
            float shift = Mathf.Clamp(desiredNameLeft - nameField.offsetMin.x, 0f, 2 * FallbackShift);
            _logger.Debug?.Log($"Name field shift {shift} (configurator right {configuratorRight}, name left {nameField.offsetMin.x}).");
            return shift;
        }

        private Sprite LoadPasteSprite()
        {
            if (_pasteSprite != null)
            {
                return _pasteSprite;
            }

            string path = Path.Combine(Path.GetDirectoryName(typeof(IconConfiguratorButtons).Assembly.Location) ?? ".", "Resources", "PasteIcons.png");
            try
            {
                _pasteSprite = FileTextureLoader.LoadTextureAsSprite(path, out Texture2D texture);
                texture.name = _pasteSprite.name = "BlueprintManager.PasteIcons";
            }
            catch (Exception e)
            {
                _logger.Warning?.Log($"Could not load paste icon '{path}': {e.Message}");
            }

            return _pasteSprite;
        }

        private void WarnMissingLayoutOnce()
        {
            if (_warnedMissingLayout)
            {
                return;
            }

            _warnedMissingLayout = true;
            _logger.Warning?.Log("Edit dialog layout changed (icon configurator or name field not found); copy/paste buttons disabled.");
        }
    }
}
