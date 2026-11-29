using System;
using System.Collections.Generic;
using BlueprintManager.Icons;
using UnityEngine;
using UnityEngine.UI;
using ILogger = Core.Logging.ILogger;

namespace BlueprintManager.UI
{
    /// <summary>
    /// Tab row of the icon chooser: highlights the selected tab and shows only its tiles (work done on click only).
    /// Once the grid has its real width, it gets the height of the full "All" grid as minimum, so switching tabs
    /// does not resize the dialog. That measure runs for a few frames at most, then the component stops updating.
    /// </summary>
    internal sealed class IconTabsView : MonoBehaviour
    {
        private readonly List<(string Key, HUDIconButton Button, HUDLocalizedText Label)> _tabs =
            new List<(string, HUDIconButton, HUDLocalizedText)>();

        private readonly List<HUDChooseBlueprintIconSprite> _tiles = new List<HUDChooseBlueprintIconSprite>();
        private RectTransform _grid;
        private Color _activeColor;
        private Color _inactiveColor;
        private Action<string> _onSelected;
        private ILogger _logger;
        private int _measureFramesLeft = MaxMeasureFrames;

        private const int MaxMeasureFrames = 30;
        private const int MinColumns = 4;

        public void AddTab(string key, HUDIconButton button, HUDLocalizedText label)
        {
            _tabs.Add((key, button, label));
            button.OnClick.AddListener(() =>
            {
                Select(key);
                _onSelected?.Invoke(key);
            });
        }

        public void Init(RectTransform grid, Color activeColor, Color inactiveColor, Action<string> onSelected, ILogger logger)
        {
            _grid = grid;
            _activeColor = activeColor;
            _inactiveColor = inactiveColor;
            _onSelected = onSelected;
            _logger = logger;
        }

        private void LateUpdate()
        {
            if (TryLockGridHeight() || --_measureFramesLeft <= 0)
            {
                enabled = false;
            }
        }

        /// <summary>Height of the grid with every tile shown, from the grid's real width and layout settings.</summary>
        private bool TryLockGridHeight()
        {
            var layout = _grid != null ? _grid.GetComponent<GridLayoutGroup>() : null;
            if (layout == null)
            {
                return true; // unknown layout: keep native behaviour
            }

            Vector2 cell = layout.cellSize, gap = layout.spacing;
            RectOffset pad = layout.padding;
            int columns = layout.constraint == GridLayoutGroup.Constraint.FixedColumnCount
                ? layout.constraintCount
                : Mathf.FloorToInt((_grid.rect.width - pad.horizontal + gap.x) / (cell.x + gap.x));
            if (columns < MinColumns)
            {
                return false; // layout not computed yet
            }

            _grid.GetComponentsInChildren(true, _tiles);
            int rows = Mathf.CeilToInt(_tiles.Count / (float)columns);
            _tiles.Clear();
            float height = pad.vertical + rows * cell.y + Mathf.Max(0, rows - 1) * gap.y;
            var size = _grid.GetComponent<LayoutElement>() ?? _grid.gameObject.AddComponent<LayoutElement>();
            size.minHeight = height;
            _logger?.Debug?.Log($"Icon grid height locked to {height} ({columns} columns, {rows} rows).");
            return true;
        }

        public void Select(string key)
        {
            foreach (var (tabKey, button, label) in _tabs)
            {
                bool active = tabKey == key;
                button.Active = active;
                label.Color = active ? _activeColor : _inactiveColor;
            }

            // Tiles are owned by the chooser; read them again each time in case it rebuilt its list.
            _grid.GetComponentsInChildren(true, _tiles);
            foreach (HUDChooseBlueprintIconSprite tile in _tiles)
            {
                bool shown = IconCategories.IsShown(tile.IconId.Id, key);
                if (tile.gameObject.activeSelf != shown)
                {
                    tile.gameObject.SetActive(shown);
                }
            }

            _tiles.Clear();
        }
    }
}
