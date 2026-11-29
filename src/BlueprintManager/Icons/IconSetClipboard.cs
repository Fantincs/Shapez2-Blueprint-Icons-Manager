using System;

namespace BlueprintManager.Icons
{
    /// <summary>
    /// The copied icon set. Kept as the game's serialized slots so empty slots stay exactly as they were
    /// (<c>null</c> vs <c>"icon:Empty"</c>). Saved immediately on copy: the game never calls
    /// <c>IMod.Dispose()</c> on exit, so nothing may wait for shutdown.
    /// </summary>
    internal sealed class IconSetClipboard
    {
        private readonly IconSetStore _store;
        private string[] _slots;

        public IconSetClipboard(IconSetStore store)
        {
            _store = store;
            _slots = store.TryLoad();
        }

        public bool HasContent => _slots != null;

        public event Action Changed;

        public void Copy(BlueprintIcon icon)
        {
            if (icon == null)
            {
                return;
            }

            _slots = icon.Serialize().Data;
            _store.Save(_slots);
            Changed?.Invoke();
        }

        /// <summary>Builds a fresh icon from the copied slots, or returns null if nothing was copied.</summary>
        public BlueprintIcon CreateIcon()
        {
            if (_slots == null)
            {
                return null;
            }

            // Copy the array so the stored slots can never be altered through the game's objects.
            return BlueprintIcon.FromSerialized(new SerializedBlueprintIcon { Data = (string[])_slots.Clone() });
        }
    }
}
