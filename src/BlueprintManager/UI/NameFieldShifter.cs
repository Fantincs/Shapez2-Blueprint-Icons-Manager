using UnityEngine;

namespace BlueprintManager.UI
{
    /// <summary>
    /// Lives on our button container (a child of the icon configurator). While the configurator is visible,
    /// the name field and its "Name" label are pushed right to make room for the buttons; when it is hidden
    /// (e.g. a folder without Folder Icons) they get their native layout back.
    /// </summary>
    internal sealed class NameFieldShifter : MonoBehaviour
    {
        private RectTransform _field;
        private RectTransform _label;
        private float _shift;
        private bool _applied;

        /// <param name="field">Stretched input: only its left edge moves, its right edge stays put.</param>
        /// <param name="label">Fixed-size label above it: moved as a whole. May be null.</param>
        public void Init(RectTransform field, RectTransform label, float shift)
        {
            _field = field;
            _label = label;
            _shift = shift;
            if (isActiveAndEnabled)
            {
                Apply(+1f);
            }
        }

        private void OnEnable()
        {
            Apply(+1f);
        }

        private void OnDisable()
        {
            Apply(-1f);
        }

        private void Apply(float direction)
        {
            bool wantApplied = direction > 0f;
            if (_applied == wantApplied || _field == null || _shift <= 0f)
            {
                return;
            }

            var delta = new Vector2(direction * _shift, 0f);
            _field.offsetMin += delta;
            if (_label != null)
            {
                _label.anchoredPosition += delta;
            }

            _applied = wantApplied;
        }
    }
}
