using System;
using System.Collections.Generic;

namespace Softform.Core
{
    /// <summary>
    /// Per-avatar-build registry of shared objects (sensors, the shared menu root, ...), so each one is created once
    /// no matter how many modules ask for it.
    /// </summary>
    public sealed class SensorRegistry
    {
        readonly Dictionary<string, object> _items = new Dictionary<string, object>();

        public bool Contains(string key) => _items.ContainsKey(key);

        public T GetOrCreate<T>(string key, Func<T> factory) where T : class
        {
            if (_items.TryGetValue(key, out var existing)) return (T)existing;
            var created = factory();
            _items[key] = created;
            return created;
        }
    }

    /// <summary>State shared by every Softform pass during one avatar build (via BuildContext.GetState).</summary>
    public sealed class SoftformBuildState
    {
        public readonly SensorRegistry Sensors = new SensorRegistry();
    }
}
