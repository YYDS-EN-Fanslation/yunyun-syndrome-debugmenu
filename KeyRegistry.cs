using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace YunDebugMenu
{
    /// <summary>
    /// Loads keys.json (dumped by dump_keys.py) and provides:
    ///  - m_Id -> (table, key) reverse lookup
    ///  - key substring search across all tables
    ///  - table -> all keys enumeration
    ///
    /// Place keys.json alongside YunDebugMenu.dll.
    /// If missing, manual add still works but only by exact key+table.
    /// </summary>
    public static class KeyRegistry
    {
        public struct KeyEntry
        {
            public string Table;
            public string Key;
            public long   MId;
        }

        private static Dictionary<long,   KeyEntry>         s_ById    = new Dictionary<long, KeyEntry>();
        private static Dictionary<string, List<KeyEntry>>   s_ByTable = new Dictionary<string, List<KeyEntry>>();
        private static List<KeyEntry>                        s_All     = new List<KeyEntry>();
        private static bool s_Loaded = false;
        private static bool s_Failed = false;

        public static bool IsLoaded => s_Loaded;
        public static int  TotalKeys => s_All.Count;

        /// <summary>Call once. Loads keys.json from the mod folder.</summary>
        public static void EnsureLoaded()
        {
            if (s_Loaded || s_Failed) return;

            // Look for keys.json next to the DLL or in game root
            string dllDir = Path.GetDirectoryName(
                System.Reflection.Assembly.GetExecutingAssembly().Location) ?? "";
            string[] candidates = {
                Path.Combine(dllDir, "keys.json"),
                Path.Combine(Application.dataPath, "..", "keys.json"),
                Path.Combine(Application.persistentDataPath, "YunDebugMenu", "keys.json"),
            };

            string? found = null;
            foreach (var p in candidates)
                if (File.Exists(p)) { found = p; break; }

            if (found == null)
            {
                Debug.LogWarning("YDM KeyRegistry: keys.json not found — manual add requires exact table+key");
                s_Failed = true;
                return;
            }

            try
            {
                // Use JObject to preserve integer precision — deserializing m_Id as
                // 'object' causes Newtonsoft to use double, losing precision on large IDs.
                var jobj = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(found));

                foreach (var tableProp in jobj.Properties())
                {
                    string table = tableProp.Name;
                    var list = new List<KeyEntry>();

                    foreach (var item in tableProp.Value)
                    {
                        string key = item["key"]?.ToString() ?? "";
                        long   mid = item["m_Id"]?.Value<long>() ?? 0;
                        if (string.IsNullOrEmpty(key)) continue;

                        var entry = new KeyEntry { Table = table, Key = key, MId = mid };
                        s_All.Add(entry);
                        s_ById[mid] = entry;
                        list.Add(entry);
                    }
                    s_ByTable[table] = list;
                }

                s_Loaded = true;
                Debug.Log($"YDM KeyRegistry: loaded {s_All.Count} keys across {s_ByTable.Count} tables from {found}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"YDM KeyRegistry: failed to load keys.json: {ex.Message}");
                s_Failed = true;
            }
        }

        /// <summary>Resolve a numeric m_Id string to (table, key). Returns null if not found.</summary>
        public static KeyEntry? ResolveId(string input)
        {
            EnsureLoaded();
            if (long.TryParse(input, out long mid) && s_ById.TryGetValue(mid, out var e))
                return e;
            return null;
        }

        /// <summary>
        /// Find a key by name, searching all tables.
        /// Returns first match (exact), or null if not found.
        /// </summary>
        public static KeyEntry? FindKey(string key, string? preferTable = null)
        {
            EnsureLoaded();
            if (!s_Loaded) return null;

            // Prefer the specified table
            if (preferTable != null && s_ByTable.TryGetValue(preferTable, out var tbl))
                foreach (var e in tbl)
                    if (e.Key == key) return e;

            // Search all tables
            foreach (var e in s_All)
                if (e.Key == key) return e;

            return null;
        }

        /// <summary>Search key names containing a substring, across all tables.</summary>
        public static List<KeyEntry> Search(string query, int maxResults = 50)
        {
            EnsureLoaded();
            var q = query.ToLower();
            var results = new List<KeyEntry>();
            foreach (var e in s_All)
            {
                if (e.Key.ToLower().Contains(q) || e.Table.ToLower().Contains(q))
                {
                    results.Add(e);
                    if (results.Count >= maxResults) break;
                }
            }
            return results;
        }

        /// <summary>All keys in a given table.</summary>
        public static List<KeyEntry> GetTable(string table)
        {
            EnsureLoaded();
            return s_ByTable.TryGetValue(table, out var list) ? list : new List<KeyEntry>();
        }

        public static IReadOnlyList<KeyEntry> All => s_All;
    }
}