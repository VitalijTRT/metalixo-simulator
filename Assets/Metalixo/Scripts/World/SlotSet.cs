using System;
using System.Collections.Generic;
using UnityEngine;

namespace Metalixo
{
    /// <summary>Remembers which Asset Store model stands in for which object.</summary>
    public class SlotSet : ScriptableObject
    {
        [Serializable] public class Entry { public string key; public GameObject prefab; public float turn; }
        public List<Entry> entries = new List<Entry>(); public List<StoreCat.Move> cat = new List<StoreCat.Move>();
        public Entry Get(string key) { foreach (var e in entries) if (e.key == key) return e; var n = new Entry { key = key }; entries.Add(n); return n; }
    }
}
