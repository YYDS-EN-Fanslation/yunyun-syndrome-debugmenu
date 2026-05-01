using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using GameStateStructure;

namespace YunDebugMenu
{
    /// <summary>
    /// Single point of contact for all game/engine API calls.
    /// When the game updates and renames something, fix it here only.
    ///
    /// Depends on:
    ///   Unity.Localization.dll     (UnityEngine.Localization.*)
    ///   Unity.ResourceManager.dll  (AsyncOperationHandle + WaitForCompletion)
    ///   App.dll                    (App.HUDScene)
    ///   GameStateStructure.dll     (GameStateManager)
    ///   UVMBinding.Localization    (LocalizeStringBinder, LocalizeTextKey)
    /// </summary>
    public static class GameBridge
    {
        // ── Reflection cache ──────────────────────────────────────────────────

        private static FieldInfo s_MVField;

        private static FieldInfo MVField
        {
            get
            {
                if (s_MVField != null) return s_MVField;
                s_MVField = typeof(UVMBinding.Binders.LocalizeStringBinder)
                    .GetField("m_Value",
                        BindingFlags.NonPublic | BindingFlags.Instance);
                return s_MVField;
            }
        }

        // ── HUD / Scene jumping ───────────────────────────────────────────────

        public static App.HUDScene? GetHUD()
        {
            foreach (var s in GameStateManager.All.GetAllStates<App.HUDScene>())
                return s;
            return null;
        }

        public static bool PlayScene(string path)
        {
            var hud = GetHUD();
            if (hud == null) return false;

            // Some scene types live in subdirectories under anovel/scenario/.
            // Paths confirmed via AssetStudio container inspection.
            string resolvedPath;
            if (path.StartsWith("conspiracy_theory_"))
                resolvedPath = "conspiracytheory/" + path;
            else if (path.StartsWith("follower_"))
                resolvedPath = "follower/" + path;
            else if (path.StartsWith("qlogos_") || path.StartsWith("ylogos_"))
                resolvedPath = "qlogos/" + path;
            else
                resolvedPath = path;

            hud.PlayEventAndReload(resolvedPath);
            return true;
        }

        // ── String table: read ────────────────────────────────────────────────

        /// <summary>
        /// Resolve the current localised value via LocalizedString.
        /// Same path as LocalizeTextKey.ToString().
        /// </summary>
        public static string GetString(string table, string entry)
        {
            if (string.IsNullOrEmpty(entry)) return null;
            try
            {
                using var ls = new LocalizedString();
                if (!string.IsNullOrEmpty(table))
                    ls.TableReference = table;
                ls.TableEntryReference = entry;
                return ls.GetLocalizedString();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"YDM GetString({table},{entry}): {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Get the raw source value from the StringTable (no SmartFormat applied).
        /// Uses WaitForCompletion — safe from Update/OnGUI (main thread, table usually cached).
        /// </summary>
        public static string GetRawValue(string table, string entry)
        {
            try
            {
                var tbl = GetTableSync(table);
                if (tbl == null) return null;
                var e = tbl.GetEntry(entry);
                return e?.Value;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"YDM GetRawValue({table},{entry}): {ex.Message}");
                return null;
            }
        }

        // ── String table: write ───────────────────────────────────────────────

        /// <summary>
        /// Overwrite an entry in the in-memory StringTable.
        /// Does NOT write to any .bundle on disk.
        /// Call RefreshAllBinders() after to push to live UI.
        /// </summary>
        public static bool SetString(string table, string entry, string value)
        {
            try
            {
                var tbl = GetTableSync(table);
                if (tbl == null)
                {
                    Debug.LogWarning($"YDM SetString: table '{table}' not found");
                    return false;
                }
                var e = tbl.GetEntry(entry);
                if (e == null)
                {
                    Debug.LogWarning($"YDM SetString: entry '{entry}' not in '{table}'");
                    return false;
                }
                e.Value = value;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"YDM SetString({table},{entry}): {ex.Message}");
                return false;
            }
        }

        // ── Table helper ──────────────────────────────────────────────────────

        /// <summary>
        /// Synchronously load a StringTable by name.
        /// Tries the name as-is first, then with "_en" appended, since
        /// SharedTableData collection names (Text, ScoreData) differ from
        /// bundle asset names (Text_en, ScoreData_en).
        /// </summary>
        private static StringTable GetTableSync(string tableName)
        {
            // Try exact name first
            var op = LocalizationSettings.StringDatabase.GetTableAsync(tableName);
            var result = op.WaitForCompletion() as StringTable;
            if (result != null) return result;

            // Try with _en suffix (SharedTableData name vs bundle asset name)
            if (!tableName.EndsWith("_en"))
            {
                op = LocalizationSettings.StringDatabase.GetTableAsync(tableName + "_en");
                result = op.WaitForCompletion() as StringTable;
                if (result != null) return result;
            }

            // Try stripping _en suffix
            if (tableName.EndsWith("_en"))
            {
                op = LocalizationSettings.StringDatabase.GetTableAsync(
                    tableName.Substring(0, tableName.Length - 3));
                result = op.WaitForCompletion() as StringTable;
            }

            return result as StringTable;
        }

        // ── Binder scanning ───────────────────────────────────────────────────

        public struct BinderInfo
        {
            public string Table;
            public string Entry;
            public string ResolvedValue;
        }

        // Reflection cache for LocalizeTextBinder.m_StringReference
        private static FieldInfo s_StrRefField;
        private static FieldInfo StrRefField
        {
            get
            {
                if (s_StrRefField != null) return s_StrRefField;
                s_StrRefField = typeof(UVMBinding.Binders.LocalizeTextBinder)
                    .GetField("m_StringReference",
                        BindingFlags.NonPublic | BindingFlags.Instance);
                return s_StrRefField;
            }
        }

        /// <summary>
        /// Walk all active LocalizeStringBinder AND LocalizeTextBinder components
        /// in the current scene. LocalizeTextBinder is what dialogue boxes use.
        /// </summary>
        public static List<BinderInfo> ScanSceneBinders()
        {
            var results = new List<BinderInfo>();
            var seen    = new HashSet<string>(); // dedup table::entry

            // ── LocalizeStringBinder (uses LocalizeTextKey / m_Value) ──
            try
            {
                var fi = MVField;
                if (fi != null)
                {
                    var binders = UnityEngine.Object
                        .FindObjectsByType<UVMBinding.Binders.LocalizeStringBinder>(
                            FindObjectsSortMode.None);

                    foreach (var binder in binders)
                    {
                        var key = (UVMBinding.Binders.LocalizeTextKey)fi.GetValue(binder);
                        if (key.RawText) continue;
                        if (string.IsNullOrEmpty(key.Entry)) continue;

                        string k = $"{key.Table}::{key.Entry}";
                        if (!seen.Add(k)) continue;

                        results.Add(new BinderInfo
                        {
                            Table         = key.Table ?? "",
                            Entry         = key.Entry,
                            ResolvedValue = GetString(key.Table, key.Entry) ?? "",
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"YDM ScanSceneBinders (StringBinder): {ex.Message}");
            }

            // ── LocalizeTextBinder (uses LocalizedString / m_StringReference) ──
            // This is what dialogue text boxes use — TableReference + TableEntryReference
            try
            {
                var fi = StrRefField;
                if (fi != null)
                {
                    var binders = UnityEngine.Object
                        .FindObjectsByType<UVMBinding.Binders.LocalizeTextBinder>(
                            FindObjectsSortMode.None);

                    foreach (var binder in binders)
                    {
                        var ls = (LocalizedString)fi.GetValue(binder);

                        // Implicit cast to string gives the plain name
                        string table = (string)ls.TableReference ?? "";
                        string entry = ls.TableEntryReference.Key ?? ls.TableEntryReference.ToString() ?? "";

                        if (string.IsNullOrEmpty(entry)) continue;

                        string k = $"{table}::{entry}";
                        if (!seen.Add(k)) continue;

                        results.Add(new BinderInfo
                        {
                            Table         = table,
                            Entry         = entry,
                            ResolvedValue = GetString(table, entry) ?? "",
                        });
                    }
                }
                else
                {
                    Debug.LogWarning("YDM ScanSceneBinders: could not reflect m_StringReference — LocalizeTextBinder skipped");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"YDM ScanSceneBinders (TextBinder): {ex.Message}");
            }

            return results;
        }

        /// <summary>
        /// Force all active LocalizeStringEvent components to re-fetch from the table.
        /// Call after SetString() to make edits visible immediately.
        /// </summary>
        public static void RefreshAllBinders()
        {
            try
            {
                var events = UnityEngine.Object
                    .FindObjectsByType<UnityEngine.Localization.Components.LocalizeStringEvent>(
                        FindObjectsSortMode.None);
                foreach (var e in events)
                    e.RefreshString();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"YDM RefreshAllBinders: {ex.Message}");
            }
        }

        // ── Bulk table load ───────────────────────────────────────────────────

        public struct TableEntry
        {
            public string Table;
            public string Entry;
            public string Value;
        }

        /// <summary>
        /// Pull every entry from every known table directly from the game.
        /// Tables load lazily — only returns what the game has loaded so far.
        /// Call after navigating to a scene to get full coverage.
        /// </summary>
        public static List<TableEntry> LoadAllTables()
        {
            var results = new List<TableEntry>();

            foreach (var tableName in KnownTables)
            {
                try
                {
                    var tbl = GetTableSync(tableName);
                    if (tbl == null) continue;

                    foreach (var kvp in tbl)
                    {
                        var entry = kvp.Value;
                        if (entry == null || string.IsNullOrEmpty(entry.Key)) continue;
                        results.Add(new TableEntry
                        {
                            Table = tableName,
                            Entry = entry.Key,
                            Value = entry.Value ?? "",
                        });
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"YDM LoadAllTables({tableName}): {ex.Message}");
                }
            }

            return results;
        }

        // ── Table names ───────────────────────────────────────────────────────

        /// <summary>
        /// Known string table collection names in this game (from SharedTableData).
        /// The Unity Localization bundle assets have _en suffix but the API
        /// accepts either form — GetTableSync handles the resolution.
        /// </summary>
        public static readonly string[] KnownTables =
        {
            "Text", "ScoreData", "ConspiracyTheory", "ConspiracyTheoryTalk",
            "PostFukidashi", "Wiki", "Dialog", "Header",
            "HUDMessage", "KaibunshoPost", "Error", "Sprite"
        };
    }
}