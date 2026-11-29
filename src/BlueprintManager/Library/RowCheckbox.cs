using System;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlueprintManager.Library
{
    /// <summary>
    /// Checkbox (and checked tint) added to one row of the blueprint library. The row itself is the game's
    /// <see cref="HUDBlueprintLibraryNavEntry"/>; rows are reused by the game, so the entry is read when needed.
    /// </summary>
    internal sealed class RowCheckbox : MonoBehaviour
    {
        public const string ObjectName = "BlueprintManager.RowCheckbox";
        private const string TintName = "BlueprintManager.RowTint";
        private const float Size = 26f;
        private const float BlueprintRightMargin = 16f;
        private const float FolderRightMargin = 42f; // leaves the folder's ">" arrow visible and clickable
        private const float TextGap = 8f;

        private static readonly FieldInfo RowTextField =
            typeof(HUDBlueprintLibraryNavEntry).GetField("UIText", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly Vector3[] Corners = new Vector3[4];
        private static readonly Color TintColor = new Color(0.96f, 0.64f, 0.23f, 0.14f);

        private HUDBlueprintLibraryNavEntry _row;
        private Image _box;
        private Image _tint;
        private Sprite _off;
        private Sprite _on;
        private TMP_Text _text;
        private float _textBaseMargin;

        public HUDBlueprintLibraryNavEntry Row => _row;

        public static RowCheckbox Attach(HUDBlueprintLibraryNavEntry row, Sprite off, Sprite on, Action<HUDBlueprintLibraryNavEntry> onToggle)
        {
            var tint = new GameObject(TintName, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            var tintRect = (RectTransform)tint.transform;
            tintRect.SetParent(row.transform, false);
            tintRect.SetAsFirstSibling(); // above the row background, below its icon and text
            tintRect.anchorMin = Vector2.zero;
            tintRect.anchorMax = Vector2.one;
            tintRect.offsetMin = tintRect.offsetMax = Vector2.zero;
            tint.GetComponent<LayoutElement>().ignoreLayout = true;
            var tintImage = tint.GetComponent<Image>();
            tintImage.color = TintColor;
            tintImage.raycastTarget = false;

            var box = new GameObject(ObjectName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(RowCheckbox));
            var rect = (RectTransform)box.transform;
            rect.SetParent(row.transform, false);
            rect.SetAsLastSibling(); // on top: its clicks never reach the row's own button
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(Size, Size);
            box.GetComponent<LayoutElement>().ignoreLayout = true;

            var checkbox = box.GetComponent<RowCheckbox>();
            checkbox._row = row;
            checkbox._box = box.GetComponent<Image>();
            checkbox._tint = tintImage;
            checkbox._off = off;
            checkbox._on = on;
            checkbox._text = (RowTextField?.GetValue(row) as Component)?.GetComponent<TMP_Text>();
            checkbox._textBaseMargin = checkbox._text != null ? checkbox._text.margin.z : 0f;
            box.GetComponent<Button>().onClick.AddListener(() => onToggle(checkbox._row));
            return checkbox;
        }

        /// <summary>Updates the box and the tint; position depends on the row kind (folder or blueprint).</summary>
        public void Refresh(bool isChecked)
        {
            bool isFolder = _row.Entry is BlueprintLibraryFolder;
            float rightMargin = isFolder ? FolderRightMargin : BlueprintRightMargin;
            ((RectTransform)transform).anchoredPosition = new Vector2(-rightMargin, 0f);
            KeepTextClearOfBox(rightMargin);
            _box.sprite = isChecked ? _on : _off;
            if (_tint.gameObject.activeSelf != isChecked)
            {
                _tint.gameObject.SetActive(isChecked);
            }
        }

        /// <summary>
        /// Long names would run under the box: adds a right margin to the row text (TMP margin, so the game's layout is
        /// untouched) so it wraps before the box. Measured on the laid-out row; before layout, assumes the text reaches the edge.
        /// </summary>
        private void KeepTextClearOfBox(float rightMargin)
        {
            if (_text == null)
            {
                return;
            }

            var rowRect = (RectTransform)_row.transform;
            float boxLeft = rowRect.rect.xMax - rightMargin - Size;
            float overlap = rightMargin + Size + TextGap;
            if (rowRect.rect.width > 0f)
            {
                _text.rectTransform.GetWorldCorners(Corners); // [2] = top right
                float textRight = rowRect.InverseTransformPoint(Corners[2]).x;
                overlap = textRight - (boxLeft - TextGap);
            }

            Vector4 margin = _text.margin;
            margin.z = _textBaseMargin + Mathf.Max(0f, overlap);
            if (!Mathf.Approximately(margin.z, _text.margin.z))
            {
                _text.margin = margin;
            }
        }

        private void OnDestroy()
        {
            if (_tint != null)
            {
                Destroy(_tint.gameObject);
            }
        }
    }
}
