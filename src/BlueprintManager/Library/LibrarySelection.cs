using System;
using System.Collections.Generic;

namespace BlueprintManager.Library
{
    /// <summary>
    /// Pure state of the blueprint library multi-select mode: whether it is on, and which entries are ticked.
    /// Entries are compared by reference (the game's library entry objects). No Unity or game types, so it is testable.
    /// </summary>
    internal sealed class LibrarySelection<T> where T : class
    {
        private readonly HashSet<T> _items = new HashSet<T>();
        private readonly List<T> _order = new List<T>(); // ticking order, so moves follow what the user did

        public event Action Changed;

        public bool Active { get; private set; }

        public int Count => _items.Count;

        public bool Contains(T item) => item != null && _items.Contains(item);

        /// <summary>Turning the mode off always forgets the ticked entries.</summary>
        public void SetActive(bool active)
        {
            if (Active == active)
            {
                return;
            }

            Active = active;
            _items.Clear();
            _order.Clear();
            Changed?.Invoke();
        }

        /// <summary>Ticks or unticks an entry; ignored outside the mode.</summary>
        public void Toggle(T item)
        {
            if (!Active || item == null)
            {
                return;
            }

            if (_items.Remove(item))
            {
                _order.Remove(item);
            }
            else
            {
                _items.Add(item);
                _order.Add(item);
            }

            Changed?.Invoke();
        }

        public void Clear()
        {
            if (_items.Count == 0)
            {
                return;
            }

            _items.Clear();
            _order.Clear();
            Changed?.Invoke();
        }

        /// <summary>
        /// Entries to move along with <paramref name="dragged"/> when it is dropped on <paramref name="target"/>:
        /// the other ticked entries, in ticking order, never the target itself. Empty when the dragged entry
        /// is not ticked (then the game's own single move is all that happens).
        /// </summary>
        public List<T> CompanionsOf(T dragged, T target)
        {
            var companions = new List<T>();
            if (!Active || !Contains(dragged))
            {
                return companions;
            }

            foreach (T item in _order)
            {
                if (!ReferenceEquals(item, dragged) && !ReferenceEquals(item, target))
                {
                    companions.Add(item);
                }
            }

            return companions;
        }
    }
}
