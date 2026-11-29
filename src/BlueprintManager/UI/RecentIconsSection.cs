using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BlueprintManager.History;
using Core.Dependency;
using Core.Events;
using Core.Localization;
using Game.Core.Research;
using ShapezShifter.SharpDetour;
using UnityEngine;
using UnityEngine.UI;
using ILogger = Core.Logging.ILogger;
using Object = UnityEngine.Object;

namespace BlueprintManager.UI
{
    /// <summary>
    /// Adds a "Recently used" row to the native icon chooser, between the Shapes grid and the Icons heading,
    /// and records every component picked in the chooser (shapes included).
    /// The row reuses clones of the chooser's own icon and shape tiles, so look and feel are native.
    /// </summary>
    internal sealed class RecentIconsSection
    {
        private const string ContentsPath = "PanelCenter/MainPanel/Contents";
        private const string SectionName = "BlueprintManager.RecentIcons";
        private const string GridName = "Grid";
        private const string BackgroundName = "HUDMinimalPanel";
        private const float HeadingToGridSpacing = 6f;
        private const int CompactVerticalPadding = 6;

        private static readonly FieldInfo DependencyResolverField =
            typeof(HUDComponent).GetField("DependencyResolver", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo CloseMethod =
            typeof(HUDDialog).GetMethod("Close", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
        private static readonly FieldInfo OnSelectedField =
            typeof(HUDChooseBlueprintIconComponentDialog).GetField("_OnSelected", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly RecentIconHistory _history;
        private readonly ILogger _logger;
        private bool _warned;

        public RecentIconsSection(RecentIconHistory history, ILogger logger)
        {
            _history = history;
            _logger = logger;
        }

        public IEnumerable<IDisposable> InstallHooks()
        {
            // HUDDialogStack.Show constructs the chooser, then calls Show(); the caller registers on OnSelected right after.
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
                // The chooser clears its listeners when released, so register again on every opening.
                chooser.OnSelected.Register(component => _history.Add(component?.Serialize()));
                RefreshSection(chooser);
            }
            catch (Exception e)
            {
                _logger.Warning?.Log($"Could not show recently used icons: {e}");
            }
        }

        private void RefreshSection(HUDChooseBlueprintIconComponentDialog chooser)
        {
            Transform contents = chooser.transform.Find(ContentsPath);
            Transform shapes = contents?.Find("Shapes");
            Transform icons = contents?.Find("Icons");
            Transform shapesHeading = contents?.Find("HUDHeading4Alternate");
            var resolver = DependencyResolverField?.GetValue(chooser) as IDependencyResolver;
            if (shapes == null || icons == null || shapesHeading == null || resolver == null || CloseMethod == null || OnSelectedField == null)
            {
                WarnOnce("Icon chooser layout or internals changed; recently used icons disabled.");
                return;
            }

            Transform section = contents.Find(SectionName) ?? CreateSection(contents, shapes, shapesHeading, resolver);
            Transform grid = section.Find(GridName);
            ClearTiles(grid);

            var iconTemplate = icons.GetComponentInChildren<HUDChooseBlueprintIconSprite>(true);
            var shapeTemplate = shapes.GetComponentInChildren<HUDChooseBlueprintIconShape>(true);
            var gameData = resolver.Resolve<IGameData>();
            int shown = 0;
            var unusable = new List<string>();
            foreach (string item in _history.Items)
            {
                if (TryAddTile(chooser, grid, item, iconTemplate, shapeTemplate, gameData, resolver))
                {
                    shown++;
                }
                else
                {
                    unusable.Add(item);
                }
            }

            if (unusable.Count > 0)
            {
                _logger.Info?.Log($"Removed {unusable.Count} unusable recent icon(s): {string.Join(", ", unusable)}");
                _history.RemoveAll(unusable);
            }

            section.gameObject.SetActive(shown > 0);
        }

        private static Transform CreateSection(Transform contents, Transform shapes, Transform shapesHeading, IDependencyResolver resolver)
        {
            var section = new GameObject(SectionName, typeof(RectTransform), typeof(VerticalLayoutGroup));
            section.transform.SetParent(contents, false);
            section.transform.SetSiblingIndex(shapes.GetSiblingIndex() + 1);
            var column = section.GetComponent<VerticalLayoutGroup>();
            column.spacing = HeadingToGridSpacing;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            GameObject heading = Object.Instantiate(shapesHeading.gameObject, section.transform, false);
            heading.name = "Heading";
            var label = heading.GetComponent<HUDLocalizedText>();
            resolver.Inject(label);
            label.Text = "blueprint-manager.recent-icons.title".T();

            var grid = new GameObject(GridName, typeof(RectTransform), typeof(GridLayoutGroup));
            grid.transform.SetParent(section.transform, false);
            CopyCompactGrid(shapes.GetComponent<GridLayoutGroup>(), grid.GetComponent<GridLayoutGroup>());

            Transform background = shapes.Find(BackgroundName);
            if (background != null)
            {
                Object.Instantiate(background.gameObject, grid.transform, false).name = BackgroundName;
            }

            return section.transform;
        }

        private static void CopyCompactGrid(GridLayoutGroup source, GridLayoutGroup target)
        {
            target.cellSize = source.cellSize;
            target.spacing = source.spacing;
            target.startCorner = source.startCorner;
            target.startAxis = source.startAxis;
            target.childAlignment = source.childAlignment;
            target.constraint = source.constraint;
            target.constraintCount = source.constraintCount;
            target.padding = new RectOffset(
                source.padding.left,
                source.padding.right,
                Mathf.Min(source.padding.top, CompactVerticalPadding),
                Mathf.Min(source.padding.bottom, CompactVerticalPadding));
        }

        private bool TryAddTile(
            HUDChooseBlueprintIconComponentDialog chooser,
            Transform grid,
            string item,
            HUDChooseBlueprintIconSprite iconTemplate,
            HUDChooseBlueprintIconShape shapeTemplate,
            IGameData gameData,
            IDependencyResolver resolver)
        {
            if (item.StartsWith("icon:"))
            {
                var iconId = new GameIconId(item.Substring("icon:".Length));
                if (iconTemplate == null || !gameData.IconIds.Contains(iconId))
                {
                    return false; // Unknown (e.g. removed by a game update): dropped from history by the caller.
                }

                var tile = Clone(iconTemplate, grid, resolver);
                tile.IconId = iconId;
                IBlueprintIconComponent component = new BlueprintIconComponentIcon(iconId);
                tile.OnClicked.Register(() => Select(chooser, component));
                return true;
            }

            if (item.StartsWith("shape:") && shapeTemplate != null)
            {
                string code = item.Substring("shape:".Length);
                var tile = Clone(shapeTemplate, grid, resolver);
                if (!tile.TryBuildView(code))
                {
                    DisposeAndDestroy(tile);
                    return false;
                }

                IBlueprintIconComponent component = new BlueprintIconComponentShape(code);
                tile.OnClicked.Register(() => Select(chooser, component));
                return true;
            }

            return false;
        }

        private static T Clone<T>(T template, Transform parent, IDependencyResolver resolver) where T : HUDComponent
        {
            GameObject clone = Object.Instantiate(template.gameObject, parent, false);
            clone.SetActive(true);
            var tile = clone.GetComponent<T>();
            resolver.Inject(tile);
            return tile;
        }

        /// <summary>Same as a native tile click: close the chooser, then publish the selection.</summary>
        private static void Select(HUDChooseBlueprintIconComponentDialog chooser, IBlueprintIconComponent component)
        {
            if (!chooser.Visible)
            {
                return;
            }

            var onSelected = OnSelectedField.GetValue(chooser) as MultiRegisterEvent<IBlueprintIconComponent>;
            CloseMethod.Invoke(chooser, null);
            onSelected?.Invoke(component);
        }

        private static void ClearTiles(Transform grid)
        {
            for (int i = grid.childCount - 1; i >= 0; i--)
            {
                Transform child = grid.GetChild(i);
                if (child.name == BackgroundName)
                {
                    continue;
                }

                var tile = child.GetComponent<HUDComponent>();
                if (tile != null)
                {
                    DisposeAndDestroy(tile);
                }
                else
                {
                    child.gameObject.SetActive(false);
                    Object.Destroy(child.gameObject);
                }
            }
        }

        /// <summary>Dispose unregisters the tile from game services (e.g. shape renderer); hide first so layout ignores it this frame.</summary>
        private static void DisposeAndDestroy(HUDComponent tile)
        {
            tile.gameObject.SetActive(false);
            tile.Dispose();
            Object.Destroy(tile.gameObject);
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
