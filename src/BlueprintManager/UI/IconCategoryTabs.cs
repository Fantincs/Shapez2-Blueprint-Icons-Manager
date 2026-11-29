using System;
using System.Collections.Generic;
using System.Reflection;
using BlueprintManager.Icons;
using Core.Dependency;
using Core.Localization;
using Game.Core.Research;
using ShapezShifter.SharpDetour;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ILogger = Core.Logging.ILogger;
using Object = UnityEngine.Object;

namespace BlueprintManager.UI
{
    /// <summary>
    /// P2: replaces the "Icons" heading of the native icon chooser by a row of category tabs.
    /// Tabs only show / hide the chooser's own tiles, so selection, sounds and tooltips stay native.
    /// The icon grid keeps the height of the full "All" grid so the dialog does not jump when switching tabs.
    /// </summary>
    internal sealed class IconCategoryTabs
    {
        private const string ContentsPath = "PanelCenter/MainPanel/Contents";
        private const string RowName = "BlueprintManager.IconTabs";
        private const string AllTabIconId = "InfiniteGoals";
        private const float TabButtonSize = 44f;
        private const float LabelHeight = 22f;
        private const float LabelSpacing = 2f;

        private static readonly FieldInfo DependencyResolverField =
            typeof(HUDComponent).GetField("DependencyResolver", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly ILogger _logger;
        private string _selectedKey = IconCategories.AllKey; // remembered for the game session
        private bool _warned;

        public IconCategoryTabs(ILogger logger)
        {
            _logger = logger;
        }

        public IEnumerable<IDisposable> InstallHooks()
        {
            yield return DetourHelper.CreatePostfixHook<HUDDialog>(
                dialog => dialog.Show(),
                dialog =>
                {
                    if (dialog is HUDChooseBlueprintIconComponentDialog chooser)
                    {
                        OnChooserShown(chooser);
                    }
                });
        }

        private void OnChooserShown(HUDChooseBlueprintIconComponentDialog chooser)
        {
            try
            {
                Transform contents = chooser.transform.Find(ContentsPath);
                var icons = contents?.Find("Icons") as RectTransform;
                var resolver = DependencyResolverField?.GetValue(chooser) as IDependencyResolver;
                if (icons == null || resolver == null)
                {
                    WarnOnce("Icon chooser layout or internals changed; category tabs disabled.");
                    return;
                }

                IconTabsView view = contents.Find(RowName)?.GetComponent<IconTabsView>()
                                    ?? CreateRow((RectTransform)contents, icons, resolver);
                view?.Select(_selectedKey);
            }
            catch (Exception e)
            {
                _logger.Warning?.Log($"Could not show icon category tabs: {e}");
            }
        }

        private IconTabsView CreateRow(RectTransform contents, RectTransform icons, IDependencyResolver resolver)
        {
            Transform heading = FindIconsHeading(icons);
            HUDIconButton template = NativeIconButton.FindTemplate(_logger);
            if (heading == null || template == null)
            {
                WarnOnce($"Category tabs unavailable (icons heading: {heading != null}, button template: {template != null}).");
                return null;
            }

            var row = new GameObject(RowName, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            try
            {
                row.transform.SetParent(contents, false);
                row.transform.SetSiblingIndex(heading.GetSiblingIndex());
                row.GetComponent<LayoutElement>().preferredHeight = TabButtonSize + LabelSpacing + LabelHeight;
                var layout = row.GetComponent<HorizontalLayoutGroup>();
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;

                var gameData = resolver.Resolve<IGameData>();
                var view = row.AddComponent<IconTabsView>();
                var headingLabel = heading.GetComponent<HUDLocalizedText>();
                Color activeColor = headingLabel.Color;
                var inactiveColor = new Color(0.78f, 0.84f, 0.9f, 0.8f);
                foreach (IconCategory category in IconCategories.Tabs)
                {
                    var (button, label) = CreateTab(row.transform, category, template, heading.gameObject, gameData, resolver);
                    view.AddTab(category.Key, button, label);
                }

                view.Init(icons, activeColor, inactiveColor, key => _selectedKey = key, _logger);

                heading.gameObject.SetActive(false);
                _logger.Debug?.Log($"Icon category tabs added ({IconCategories.Tabs.Count} tabs).");
                return view;
            }
            catch
            {
                // Never leave a half-built UI behind; the next opening of the chooser will retry.
                heading.gameObject.SetActive(true);
                Object.Destroy(row);
                throw;
            }
        }

        private static (HUDIconButton Button, HUDLocalizedText Label) CreateTab(
            Transform row,
            IconCategory category,
            HUDIconButton template,
            GameObject headingTemplate,
            IGameData gameData,
            IDependencyResolver resolver)
        {
            var cell = new GameObject($"Tab.{category.Key}", typeof(RectTransform), typeof(VerticalLayoutGroup));
            cell.transform.SetParent(row, false);
            var column = cell.GetComponent<VerticalLayoutGroup>();
            column.spacing = LabelSpacing;
            column.childAlignment = TextAnchor.UpperCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = column.childForceExpandHeight = false;

            HUDIconButton button = NativeIconButton.Clone(template, cell.transform, "Button", TabButtonSize, resolver);
            SetSize(button.gameObject, TabButtonSize, TabButtonSize, 0f);
            button.Icon = TryGetSprite(gameData, category.TabIconId ?? AllTabIconId);
            button.HasTooltip = false; // the label below already names the tab
            button.HasBadge = false;

            GameObject labelObject = Object.Instantiate(headingTemplate, cell.transform, false);
            labelObject.name = "Label";
            labelObject.SetActive(true);
            SetSize(labelObject, -1f, LabelHeight, 1f);
            var label = labelObject.GetComponent<HUDLocalizedText>();
            resolver.Inject(label);
            label.Text = $"blueprint-manager.icon-category.{category.Key}".T();
            label.Alignment = TextAlignmentOptions.Center;
            var text = labelObject.GetComponent<TMP_Text>();
            if (text != null)
            {
                // Long names (e.g. German) shrink instead of overflowing into the next tab.
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.characterSpacing = 0f;
                text.enableAutoSizing = true;
                text.fontSizeMin = 9f;
                text.fontSizeMax = 15f;
                text.overflowMode = TextOverflowModes.Ellipsis;
            }

            return (button, label);
        }

        private static void SetSize(GameObject target, float width, float height, float flexibleWidth)
        {
            var element = target.GetComponent<LayoutElement>() ?? target.AddComponent<LayoutElement>();
            element.preferredWidth = width;
            element.preferredHeight = height;
            element.flexibleWidth = flexibleWidth;
        }

        private static Sprite TryGetSprite(IGameData gameData, string iconId)
        {
            try
            {
                return gameData.GetIcon(new GameIconId(iconId));
            }
            catch
            {
                return null; // icon removed by a game update: the tab keeps its label
            }
        }

        /// <summary>The native "Icons" heading: the closest previous sibling of the grid that is a localized text.</summary>
        private static Transform FindIconsHeading(Transform icons)
        {
            Transform parent = icons.parent;
            for (int i = icons.GetSiblingIndex() - 1; i >= 0 && i >= icons.GetSiblingIndex() - 3; i--)
            {
                Transform sibling = parent.GetChild(i);
                if (sibling.GetComponent<HUDLocalizedText>() != null)
                {
                    return sibling;
                }
            }

            return null;
        }

        private void WarnOnce(string message)
        {
            if (_warned)
            {
                return;
            }

            _warned = true;
            _logger.Warning?.Log(message);
        }
    }
}
