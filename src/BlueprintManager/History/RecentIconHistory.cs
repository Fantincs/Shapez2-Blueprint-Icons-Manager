using System;
using System.Collections.Generic;

namespace BlueprintManager.History
{
    /// <summary>
    /// Most-recently-used list of icon components in the game's serialized form (<c>"icon:…"</c> / <c>"shape:…"</c>).
    /// Newest first, no duplicates, bounded. Empty slots are never recorded.
    /// Pure logic: persistence is wired by the caller through <see cref="Changed"/>.
    /// </summary>
    internal sealed class RecentIconHistory
    {
        public const string EmptyIcon = "icon:Empty";

        private readonly List<string> _items = new List<string>();
        private readonly int _capacity;

        public RecentIconHistory(int capacity, IEnumerable<string> initialItems = null)
        {
            _capacity = capacity;
            if (initialItems == null)
            {
                return;
            }

            foreach (string item in initialItems)
            {
                if (IsRecordable(item) && !_items.Contains(item) && _items.Count < _capacity)
                {
                    _items.Add(item);
                }
            }
        }

        public event Action Changed;

        public IReadOnlyList<string> Items => _items;

        /// <summary>Moves (or inserts) the item to the front.</summary>
        public void Add(string item)
        {
            if (Promote(item))
            {
                Changed?.Invoke();
            }
        }

        /// <summary>Adds several items so that the first one ends up in front (used for a pasted set).</summary>
        public void AddAll(IReadOnlyList<string> items)
        {
            bool changed = false;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                changed |= Promote(items[i]);
            }

            if (changed)
            {
                Changed?.Invoke();
            }
        }

        /// <summary>Drops entries that can no longer be shown (e.g. an icon removed by a game update), freeing their slots.</summary>
        public void RemoveAll(IEnumerable<string> items)
        {
            var toRemove = new HashSet<string>(items);
            if (toRemove.Count > 0 && _items.RemoveAll(toRemove.Contains) > 0)
            {
                Changed?.Invoke();
            }
        }

        public static bool IsRecordable(string item)
        {
            return !string.IsNullOrEmpty(item) && item != EmptyIcon;
        }

        private bool Promote(string item)
        {
            if (!IsRecordable(item) || (_items.Count > 0 && _items[0] == item))
            {
                return false;
            }

            _items.Remove(item);
            _items.Insert(0, item);
            if (_items.Count > _capacity)
            {
                _items.RemoveAt(_items.Count - 1);
            }

            return true;
        }
    }
}
