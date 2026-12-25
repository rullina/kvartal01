using System.Collections;
using System.Collections.Generic;

namespace Kvartal.School.Fire
{
    /// <summary>
    /// Insertion-ordered set like GDScript's Dictionary. Removal preserves the order of other elements.
    /// Order determines which cells ignite before reaching the limits, so parity depends on it.
    /// </summary>
    public sealed class OrderedSet<T> : IEnumerable<T>
    {
        private readonly Dictionary<T, LinkedListNode<T>> _index = new Dictionary<T, LinkedListNode<T>>();
        private readonly LinkedList<T> _list = new LinkedList<T>();

        public int Count => _index.Count;
        public bool IsEmpty => _index.Count == 0;

        public bool Contains(T item) => _index.ContainsKey(item);

        public bool Add(T item)
        {
            if (_index.ContainsKey(item)) return false;
            _index[item] = _list.AddLast(item);
            return true;
        }

        public bool Remove(T item)
        {
            if (!_index.TryGetValue(item, out var node)) return false;
            _list.Remove(node);
            _index.Remove(item);
            return true;
        }

        public T First => _list.First.Value;

        /// <summary>A snapshot allows changes to the set during iteration.</summary>
        public T[] ToArray()
        {
            var result = new T[_index.Count];
            _list.CopyTo(result, 0);
            return result;
        }

        public IEnumerator<T> GetEnumerator() => _list.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
