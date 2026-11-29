using BlueprintManager.History;
using BlueprintManager.Icons;
using UnityEngine;

namespace BlueprintManager.UI
{
    /// <summary>Click handling and enabled state of the copy/paste buttons of one edit dialog.</summary>
    internal sealed class IconButtonsView : MonoBehaviour
    {
        private IconSetClipboard _clipboard;
        private RecentIconHistory _history;
        private HUDBlueprintIconConfigurator _configurator;
        private HUDIconButton _copy;
        private HUDIconButton _paste;
        private CanvasGroup _pasteGroup;
        private float _disabledAlpha;

        public void Init(IconSetClipboard clipboard, RecentIconHistory history, HUDBlueprintIconConfigurator configurator, HUDIconButton copy, HUDIconButton paste, float disabledAlpha)
        {
            _clipboard = clipboard;
            _history = history;
            _configurator = configurator;
            _copy = copy;
            _paste = paste;
            _pasteGroup = paste.GetComponent<CanvasGroup>();
            _disabledAlpha = disabledAlpha;
            _copy.OnClick.AddListener(OnCopy);
            _paste.OnClick.AddListener(OnPaste);
        }

        public void Refresh()
        {
            bool canPaste = _clipboard.HasContent;
            _paste.Interactable = canPaste;

            // The native disabled look (alpha 0.08) makes the button nearly invisible; keep it readable as "greyed out".
            if (!canPaste && _pasteGroup != null)
            {
                _pasteGroup.alpha = _disabledAlpha;
            }
        }

        private void OnDestroy()
        {
            _copy?.OnClick.RemoveListener(OnCopy);
            _paste?.OnClick.RemoveListener(OnPaste);
        }

        private void OnCopy()
        {
            _clipboard.Copy(_configurator.Icon);
            _copy.PlayClickAnimation();
            Refresh();
        }

        private void OnPaste()
        {
            BlueprintIcon icon = _clipboard.CreateIcon();
            if (icon == null)
            {
                return;
            }

            _configurator.Icon = icon;
            _history.AddAll(icon.Serialize().Data); // Pasted icons count as used.
            _paste.PlayClickAnimation();
            HUDTheme.AnimateElementInteracted(_configurator.transform);
        }
    }
}
