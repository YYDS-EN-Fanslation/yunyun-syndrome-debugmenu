using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Newtonsoft.Json;

namespace YunDebugMenu
{
    /// <summary>
    /// Tab — Live Unity Localization string editor.
    /// Loads entries directly from the game's string tables — no JSON file needed.
    /// Refresh rescans all loaded tables and adds any new entries.
    /// </summary>
    public class StringsEditor
    {
        // ── Public state ──────────────────────────────────────────────────────
        public int  PendingCount => m_Pending.Count;
        public Rect DetailRect => m_DetailRow != null ? m_DetailRect : new Rect(-9999, -9999, 0, 0);

        // ── Internal ──────────────────────────────────────────────────────────
        private StyleKit m_SK;

        // All entries
        private List<EntryRow> m_Rows = new List<EntryRow>();

        // Pending edits: "table::entry" → new value
        private Dictionary<string, string> m_Pending = new Dictionary<string, string>();

        // Original values for revert
        private Dictionary<string, string> m_Originals = new Dictionary<string, string>();

        // Ref data loaded flag
        private bool m_RefLoaded = false;

        // Status message
        private string m_Status = "";
        private float  m_StatusTime = 0f;
        private const float StatusDuration = 3f;

        // Manual entry fields
        private string m_ManualTable = "Text";
        private string m_ManualEntry = "";
        private bool   m_TableDropdown = false;

        // Key search
        private string              m_KeySearch  = "";
        private List<KeyRegistry.KeyEntry> m_KeyResults = new();
        private bool                m_ShowKeySearch = false;

        // Auto-load flag
        private bool m_OverridesLoaded = false;

        // ── Data ──────────────────────────────────────────────────────────────

        private class EntryRow
        {
            public string Table;
            public string Entry;
            public string Japanese   = "";   // from strings.json ref
            public string OriginalValue;
            public string EditValue;
            public bool   Applied;
        }

        private static string SaveDir =>
            Path.Combine(Application.persistentDataPath, "YunDebugMenu");
        private static string PendingPath =>
            Path.Combine(SaveDir, "pending_edits.json");
        private static string OverridesPath =>
            Path.Combine(SaveDir, "yun_overrides.json");

        // ── Init ──────────────────────────────────────────────────────────────

        public StringsEditor(StyleKit sk)
        {
            m_SK = sk;
        }

        /// <summary>Call once on first draw to load ref data and persisted overrides.</summary>
        public void EnsureOverridesLoaded()
        {
            if (m_OverridesLoaded) return;
            m_OverridesLoaded = true;
            LoadRefData();
            LoadAndApplyOverrides();
        }

        void LoadRefData()
        {
            if (m_RefLoaded) return;
            m_RefLoaded = true;
            LoadFromGameTables();
        }

        void LoadFromGameTables()
        {
            try
            {
                var entries = GameBridge.LoadAllTables();
                if (entries.Count == 0)
                {
                    SetStatus("No tables loaded yet — press Refresh after a scene loads");
                    return;
                }

                int added = 0;
                foreach (var e in entries)
                {
                    string k = $"{e.Table}::{e.Entry}";
                    if (m_Rows.Any(r => r.Table == e.Table && r.Entry == e.Entry)) continue;
                    m_Rows.Add(new EntryRow
                    {
                        Table         = e.Table,
                        Entry         = e.Entry,
                        Japanese      = "",
                        OriginalValue = e.Value,
                        EditValue     = m_Pending.ContainsKey(k) ? m_Pending[k] : e.Value,
                        Applied       = m_Pending.ContainsKey(k),
                    });
                    m_Originals[k] = e.Value;
                    added++;
                }

                SetStatus($"Loaded {added} entries from game tables");
                Debug.Log($"YDM StringsEditor: loaded {added} entries from game");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"YDM StringsEditor LoadFromGameTables: {ex.Message}");
                SetStatus($"Load failed: {ex.Message}");
            }
        }

        // ── Split layout state ────────────────────────────────────────────────
        private string  m_SelTable    = "";
        private Vector2 m_TableScroll;
        private Vector2 m_EntryScroll;
        private string  m_EntrySearch = "";
        private string  m_LastSearch  = "";
        private int     m_Page        = 0;
        private const int PageSize    = 50;

        // ── Draw ──────────────────────────────────────────────────────────────

        public void Draw()
        {
            EnsureOverridesLoaded();

            GUILayout.Space(2);

            // ── Toolbar ──
            GUILayout.BeginHorizontal();
            GUILayout.Space(2);

            if (GUILayout.Button("Apply all", m_SK.BtnSuccess, GUILayout.Width(80), GUILayout.Height(22)))
                ApplyAll();

            GUILayout.Space(2);

            if (GUILayout.Button("Revert all", m_SK.BtnDanger, GUILayout.Width(80), GUILayout.Height(22)))
                RevertAll();

            GUILayout.Space(2);

            if (GUILayout.Button("Export JSON", m_SK.BtnCenter, GUILayout.Width(86), GUILayout.Height(22)))
                ExportPending();

            GUILayout.EndHorizontal();

            GUILayout.Space(3);

            // ── Manual entry row ──
            GUILayout.BeginHorizontal();
            GUILayout.Space(2);
            GUILayout.Label("Table:", m_SK.Muted, GUILayout.Width(36));
            m_ManualTable = GUILayout.TextField(m_ManualTable, m_SK.Search, GUILayout.Width(110));
            if (GUILayout.Button("▾", m_SK.Icon, GUILayout.Width(18), GUILayout.Height(22)))
                m_TableDropdown = !m_TableDropdown;
            GUILayout.Space(4);
            GUILayout.Label("Key/m_Id:", m_SK.Muted, GUILayout.Width(58));
            string prevEntry = m_ManualEntry;
            m_ManualEntry = GUILayout.TextField(m_ManualEntry, m_SK.Search, GUILayout.Width(160));
            if (m_ManualEntry != prevEntry && long.TryParse(m_ManualEntry, out _))
            {
                var resolved = KeyRegistry.ResolveId(m_ManualEntry);
                if (resolved.HasValue)
                {
                    m_ManualTable = resolved.Value.Table;
                    m_ManualEntry = resolved.Value.Key;
                    SetStatus($"Resolved → {resolved.Value.Table}::{resolved.Value.Key}");
                }
            }
            if (GUILayout.Button("Add", m_SK.BtnSuccess, GUILayout.Width(40), GUILayout.Height(22)))
                AddManualEntry(m_ManualTable, m_ManualEntry);
            if (GUILayout.Button("?", m_SK.Icon, GUILayout.Width(18), GUILayout.Height(22)))
                m_ShowKeySearch = !m_ShowKeySearch;
            GUILayout.Space(2);
            GUILayout.EndHorizontal();

            // Table picker dropdown
            if (m_TableDropdown)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(44);
                GUILayout.BeginVertical();
                foreach (var t in GameBridge.KnownTables)
                {
                    if (GUILayout.Button(t, m_SK.Btn))
                    {
                        m_ManualTable   = t;
                        m_TableDropdown = false;
                    }
                }
                GUILayout.EndVertical();
                GUILayout.EndHorizontal();
            }

            // Key search panel
            if (m_ShowKeySearch)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(2);
                string prevKS = m_KeySearch;
                m_KeySearch = GUILayout.TextField(m_KeySearch, m_SK.Search, GUILayout.Width(300));
                if (m_KeySearch != prevKS)
                    m_KeyResults = KeyRegistry.Search(m_KeySearch, 20);
                if (GUILayout.Button("✕", m_SK.Icon, GUILayout.Width(18), GUILayout.Height(20)))
                { m_KeySearch = ""; m_KeyResults.Clear(); }
                GUILayout.Space(2);
                GUILayout.EndHorizontal();

                foreach (var r in m_KeyResults)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Space(4);
                    GUILayout.Label(r.Table, m_SK.Dim, GUILayout.Width(110));
                    if (GUILayout.Button(r.Key, m_SK.Btn))
                    {
                        m_ManualTable   = r.Table;
                        m_ManualEntry   = r.Key;
                        m_ShowKeySearch = false;
                        m_KeyResults.Clear();
                    }
                    GUILayout.EndHorizontal();
                }
                if (m_KeyResults.Count == 0 && m_KeySearch.Length > 1)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Space(4);
                    GUILayout.Label("no matches", m_SK.Dim);
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.Space(2);

            // ── Status bar ──
            if (!string.IsNullOrEmpty(m_Status) && Time.realtimeSinceStartup < m_StatusTime)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(4);
                GUILayout.Label(m_Status, m_SK.Header);
                GUILayout.EndHorizontal();
                GUILayout.Space(1);
            }

            // ── Split layout ──
            GUILayout.BeginHorizontal();

            // ── Left: table list ──
            GUILayout.BeginVertical(GUILayout.Width(115));
            GUILayout.Label("TABLES", m_SK.Sep);
            m_TableScroll = GUILayout.BeginScrollView(m_TableScroll);

            bool allSelected = m_SelTable == "";
            if (GUILayout.Button("All", allSelected ? m_SK.SidebarActive : m_SK.Sidebar))
            {
                m_SelTable    = "";
                m_EntryScroll = Vector2.zero;
                m_EntrySearch = "";
                m_Page        = 0;
            }

            foreach (var t in GameBridge.KnownTables)
            {
                bool hasPending = m_Pending.Keys.Any(k => k.StartsWith(t + "::"));
                bool isSelected = m_SelTable == t;
                var style = isSelected ? m_SK.SidebarActive
                          : hasPending ? m_SK.SidebarPending
                          :              m_SK.Sidebar;
                if (GUILayout.Button(t, style))
                {
                    m_SelTable    = t;
                    m_EntryScroll = Vector2.zero;
                    m_EntrySearch = "";
                    m_Page        = 0;
                }
            }

            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.Space(4);

            // ── Right: entry list ──
            GUILayout.BeginVertical();

            // Entry search bar
            GUILayout.BeginHorizontal();
            m_EntrySearch = GUILayout.TextField(m_EntrySearch, m_SK.Search);
            if (GUILayout.Button("✕", m_SK.Icon, GUILayout.Width(20), GUILayout.Height(20)))
            {
                m_EntrySearch = "";
                m_Page        = 0;
                m_EntryScroll = Vector2.zero;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(1);

            // Reset page and scroll when search changes
            if (m_EntrySearch != m_LastSearch)
            {
                m_Page        = 0;
                m_EntryScroll = Vector2.zero;
                m_LastSearch  = m_EntrySearch;
            }

            // Build filtered list
            string eq = m_EntrySearch.ToLower();
            var filtered = new List<EntryRow>();
            foreach (var row in m_Rows)
            {
                if (!string.IsNullOrEmpty(m_SelTable) && row.Table != m_SelTable) continue;
                if (!string.IsNullOrEmpty(eq) &&
                    !row.Entry.ToLower().Contains(eq) &&
                    !row.EditValue.ToLower().Contains(eq)) continue;
                filtered.Add(row);
            }

            int totalPages = Mathf.Max(1, Mathf.CeilToInt((float)filtered.Count / PageSize));
            m_Page = Mathf.Clamp(m_Page, 0, totalPages - 1);
            int start = m_Page * PageSize;
            int end   = Mathf.Min(start + PageSize, filtered.Count);

            // Pagination bar
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{filtered.Count}", m_SK.Dim, GUILayout.Width(40));
            GUILayout.FlexibleSpace();
            if (m_Page > 0)
                if (GUILayout.Button("◀", m_SK.Icon, GUILayout.Width(20), GUILayout.Height(18)))
                { m_Page--; m_EntryScroll = Vector2.zero; }
            GUILayout.Label($"{m_Page + 1}/{totalPages}", m_SK.Dim, GUILayout.Width(40));
            if (m_Page < totalPages - 1)
                if (GUILayout.Button("▶", m_SK.Icon, GUILayout.Width(20), GUILayout.Height(18)))
                { m_Page++; m_EntryScroll = Vector2.zero; }
            GUILayout.EndHorizontal();
            GUILayout.Space(1);

            m_EntryScroll = GUILayout.BeginScrollView(m_EntryScroll);

            if (filtered.Count == 0)
            {
                GUILayout.Space(8);
                GUILayout.Label(m_Rows.Count == 0
                    ? "  No entries loaded — tables load lazily. Open a scene then press Refresh."
                    : "  No entries match.",
                    m_SK.Muted);
            }
            else
            {
                for (int i = start; i < end; i++)
                    DrawRow(filtered[i]);
            }

            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
        }

        // ── Detail window ─────────────────────────────────────────────────────
        private EntryRow? m_DetailRow   = null;
        private Rect      m_DetailRect  = new Rect(580, 50, 520, 480);
        private Vector2   m_DetailScroll;

        public void DrawDetailWindow()
        {
            if (m_DetailRow == null) return;
            m_DetailRect = GUI.Window(9997, m_DetailRect, DrawDetailContents,
                "", m_SK.Win);
            GUI.BringWindowToFront(9997);
        }

        void DrawDetailContents(int id)
        {
            if (m_DetailRow == null) return;
            var row    = m_DetailRow;
            bool isDirty   = row.EditValue != row.OriginalValue;
            bool isApplied = m_Pending.ContainsKey(RowKey(row));

            // ── Header card ──────────────────────────────────────────────────
            // Draw a solid bg strip behind the header to visually separate it
            Rect winR   = new Rect(0, 20, m_DetailRect.width, 62);
            GUI.DrawTexture(winR, m_SK.TexHeaderBg);
            // Thin divider line below header
            GUI.DrawTexture(new Rect(0, winR.yMax, m_DetailRect.width, 1), m_SK.TexDivider);

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Space(10);
            GUILayout.BeginVertical();
            // Key is large and primary
            GUILayout.Label(row.Entry, m_SK.HeaderKey, GUILayout.Height(20));
            // Table + m_Id on same dim line
            GUILayout.BeginHorizontal();
            GUILayout.Label(row.Table, m_SK.MutedMono, GUILayout.ExpandWidth(false));
            GUILayout.Space(8);
            GUILayout.Label($"m_Id  {row.Entry}", m_SK.MutedMono, GUILayout.ExpandWidth(false));
            GUILayout.Space(6);
            if (GUILayout.Button("copy", m_SK.BtnCenter, GUILayout.Width(38), GUILayout.Height(16)))
                GUIUtility.systemCopyBuffer = $"{row.Table}::{row.Entry}";
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("✕", m_SK.Icon, GUILayout.Width(22), GUILayout.Height(22)))
                m_DetailRow = null;
            GUILayout.Space(6);
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            // ── Reference fields ─────────────────────────────────────────────
            if (!string.IsNullOrEmpty(row.Japanese))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(10);
                GUILayout.Label("JP", m_SK.Dim, GUILayout.Width(30));
                GUILayout.Label(row.Japanese, m_SK.Muted);
                GUILayout.EndHorizontal();
                GUILayout.Space(2);
            }

            GUILayout.BeginHorizontal();
            GUILayout.Space(10);
            GUILayout.Label("orig", m_SK.Dim, GUILayout.Width(30));
            m_DetailScroll = GUILayout.BeginScrollView(m_DetailScroll, GUILayout.Height(34),
                GUILayout.ExpandWidth(true));
            GUILayout.Label(row.OriginalValue, m_SK.Label);
            GUILayout.EndScrollView();
            GUILayout.Space(6);
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            // Divider before translation
            GUILayout.Label("", m_SK.SepLine);

            // ── Translation label row ────────────────────────────────────────
            GUILayout.BeginHorizontal();
            GUILayout.Space(10);
            var lbl = isDirty ? m_SK.Header : m_SK.Sep;
            GUILayout.Label("TRANSLATION", lbl, GUILayout.ExpandWidth(false));
            if (isDirty && !isApplied)
            {
                GUILayout.Space(6);
                GUILayout.Label("●  modified", m_SK.Header, GUILayout.ExpandWidth(false));
            }
            else if (isApplied)
            {
                GUILayout.Space(6);
                GUILayout.Label("✔  applied", m_SK.BtnSuccess, GUILayout.ExpandWidth(false));
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4);

            // ── Textarea ─────────────────────────────────────────────────────
            // Reserve space, draw custom bg, then overlay textarea
            GUILayout.BeginHorizontal();
            GUILayout.Space(10);
            string newVal = GUILayout.TextArea(row.EditValue, m_SK.TextArea,
                GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            GUILayout.Space(10);
            GUILayout.EndHorizontal();
            if (newVal != row.EditValue)
                row.EditValue = newVal;

            // ── Footer: char count + state ───────────────────────────────────
            GUILayout.Space(2);
            GUILayout.BeginHorizontal();
            GUILayout.Space(10);
            GUILayout.Label($"{row.EditValue.Length} chars", m_SK.Dim);
            GUILayout.FlexibleSpace();
            if (isApplied)
                GUILayout.Label("applied ✔", m_SK.Header, GUILayout.ExpandWidth(false));
            else if (isDirty)
                GUILayout.Label("modified", m_SK.Header, GUILayout.ExpandWidth(false));
            else
                GUILayout.Label("unchanged", m_SK.Dim, GUILayout.ExpandWidth(false));
            GUILayout.Space(10);
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            // Divider above actions
            GUILayout.Label("", m_SK.SepLine);
            GUILayout.Space(4);

            // ── Action row ───────────────────────────────────────────────────
            GUILayout.BeginHorizontal();
            GUILayout.Space(10);
            GUI.enabled = isDirty && !isApplied;
            if (GUILayout.Button("Apply", m_SK.BtnPrimary, GUILayout.Height(26), GUILayout.Width(90)))
                ApplyRow(row);
            GUI.enabled = true;
            GUILayout.Space(6);
            if (GUILayout.Button("Scan Scene", m_SK.BtnCenter, GUILayout.Height(26), GUILayout.Width(90)))
                ScanScene();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Revert", m_SK.BtnDangerOutline, GUILayout.Height(26), GUILayout.Width(70)))
                RevertRow(row);
            GUILayout.Space(10);
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUI.DragWindow(new Rect(0, 0, 10000, 26));
        }

        void DrawRow(EntryRow row)
        {
            bool isDirty   = row.EditValue != row.OriginalValue;
            bool isPending = m_Pending.ContainsKey(RowKey(row));
            bool isActive  = m_DetailRow == row;

            var rowStyle = isActive  ? m_SK.RowBtnActive
                         : isPending ? m_SK.RowBtnPend
                         : isDirty   ? m_SK.RowBtnPend
                         :             m_SK.RowBtn;

            string tbl     = row.Table.Length > 6 ? row.Table.Substring(0, 6) : row.Table;
            string keyPart = row.Entry.Length > 28 ? row.Entry.Substring(0, 25) + "…" : row.Entry;
            string preview = row.EditValue.Replace("\n", " ");
            if (preview.Length > 32) preview = preview.Substring(0, 29) + "…";

            // Reserve the full row rect so we can draw the left accent strip
            Rect rowRect = GUILayoutUtility.GetRect(0, 36, GUILayout.ExpandWidth(true));

            // Left accent strip (3px wide)
            Texture2D strip = isActive  ? m_SK.TexStripSel
                            : isDirty   ? m_SK.TexStripPend
                            :             m_SK.TexStripNone;
            GUI.DrawTexture(new Rect(rowRect.x, rowRect.y, 3, rowRect.height), strip);

            // Row background
            Texture2D bg = isActive  ? m_SK.TexSelBg
                         : isDirty   ? StyleKit.Tex(new Color(0.16f, 0.09f, 0.02f, 1f))
                         :             m_SK.TexFieldBg;
            GUI.DrawTexture(new Rect(rowRect.x + 3, rowRect.y, rowRect.width - 3, rowRect.height), bg);

            // Text content — dim table tag, then key, then preview
            var keyStyle = isActive ? m_SK.LabelBright : m_SK.Label;
            GUI.Label(new Rect(rowRect.x + 10, rowRect.y + 3, rowRect.width - 32, 16),
                $"<color=#5a4a7a>{tbl}</color>  {keyPart}", keyStyle);
            GUI.Label(new Rect(rowRect.x + 10, rowRect.y + 20, rowRect.width - 32, 14),
                preview, m_SK.Dim);

            // Invisible button over the whole row to handle click
            if (GUI.Button(rowRect, "", GUIStyle.none))
            {
                m_DetailRow    = isActive ? (EntryRow?)null : row;
                m_DetailScroll = Vector2.zero;
            }

            // Quick-apply checkmark for dirty-not-yet-applied rows
            if (isDirty && !isPending)
            {
                Rect applyR = new Rect(rowRect.xMax - 24, rowRect.y + 7, 20, 22);
                if (GUI.Button(applyR, "✔", m_SK.BtnSuccess))
                    ApplyRow(row);
            }

            GUILayout.Space(1);
        }

        // ── Actions ───────────────────────────────────────────────────────────

        public void ScanScene()
        {
            // Pull fresh values from all loaded tables
            int before = m_Rows.Count;
            LoadFromGameTables();

            // Also scan scene binders for anything not in a known table
            var found = GameBridge.ScanSceneBinders();
            var existing = new HashSet<string>(m_Rows.Select(r => RowKey(r)));
            int added = 0;

            foreach (var info in found)
            {
                string k = $"{info.Table}::{info.Entry}";
                if (existing.Contains(k)) continue;

                string raw = GameBridge.GetRawValue(info.Table, info.Entry) ?? info.ResolvedValue;
                m_Rows.Add(new EntryRow
                {
                    Table         = info.Table,
                    Entry         = info.Entry,
                    Japanese      = "",
                    OriginalValue = raw,
                    EditValue     = m_Pending.ContainsKey(k) ? m_Pending[k] : raw,
                    Applied       = m_Pending.ContainsKey(k),
                });
                m_Originals[k] = raw;
                added++;
            }

            int total = m_Rows.Count - before + added;
            SetStatus($"Refreshed: {m_Rows.Count} entries ({total} new)");
        }

        void AddManualEntry(string table, string entry)
        {
            if (string.IsNullOrEmpty(entry)) return;

            // If entry looks like a numeric m_Id, resolve it first
            if (long.TryParse(entry, out _))
            {
                var resolved = KeyRegistry.ResolveId(entry);
                if (resolved.HasValue)
                {
                    table = resolved.Value.Table;
                    entry = resolved.Value.Key;
                    SetStatus($"Resolved m_Id → {table}::{entry}");
                }
                else
                {
                    SetStatus($"m_Id '{entry}' not found in keys.json");
                    return;
                }
            }

            // If table is blank or wrong, try to find the key across all tables
            if (string.IsNullOrEmpty(table) || GameBridge.GetRawValue(table, entry) == null)
            {
                var found = KeyRegistry.FindKey(entry, string.IsNullOrEmpty(table) ? null : table);
                if (found.HasValue)
                    table = found.Value.Table;
            }

            string k = $"{table}::{entry}";
            foreach (var r in m_Rows)
                if (RowKey(r) == k) { SetStatus("Entry already loaded"); return; }

            string? raw = GameBridge.GetRawValue(table, entry);
            if (raw == null)
            {
                // Last resort: try all known tables
                foreach (var t in GameBridge.KnownTables)
                {
                    raw = GameBridge.GetRawValue(t, entry);
                    if (raw != null) { table = t; break; }
                }
            }

            if (raw == null)
            {
                SetStatus($"'{entry}' not found in any table — check keys.json for the correct name");
                return;
            }

            k = $"{table}::{entry}";
            m_Rows.Add(new EntryRow
            {
                Table         = table,
                Entry         = entry,
                OriginalValue = raw,
                EditValue     = m_Pending.ContainsKey(k) ? m_Pending[k] : raw,
                Applied       = m_Pending.ContainsKey(k),
            });
            m_Originals[k] = raw;
            m_ManualEntry = "";
            SetStatus($"Added {table}::{entry}");
        }

        void ApplyRow(EntryRow row)
        {
            string k = RowKey(row);
            if (GameBridge.SetString(row.Table, row.Entry, row.EditValue))
            {
                m_Pending[k] = row.EditValue;
                row.Applied  = true;
                GameBridge.RefreshAllBinders();
                SetStatus($"Applied: {row.Entry}");
            }
            else
            {
                SetStatus($"Failed to apply: {row.Entry}");
            }
        }

        void ApplyAll()
        {
            int count = 0;
            foreach (var row in m_Rows)
            {
                if (row.EditValue == row.OriginalValue && !m_Pending.ContainsKey(RowKey(row)))
                    continue;
                if (GameBridge.SetString(row.Table, row.Entry, row.EditValue))
                {
                    m_Pending[RowKey(row)] = row.EditValue;
                    row.Applied = true;
                    count++;
                }
            }
            if (count > 0) GameBridge.RefreshAllBinders();
            SetStatus($"Applied {count} entries");
        }

        void RevertRow(EntryRow row)
        {
            string k = RowKey(row);
            row.EditValue = row.OriginalValue;
            row.Applied   = false;
            m_Pending.Remove(k);
            GameBridge.SetString(row.Table, row.Entry, row.OriginalValue);
            GameBridge.RefreshAllBinders();
            SetStatus($"Reverted: {row.Entry}");
        }

        void RevertAll()
        {
            foreach (var row in m_Rows)
            {
                row.EditValue = row.OriginalValue;
                row.Applied   = false;
                GameBridge.SetString(row.Table, row.Entry, row.OriginalValue);
            }
            m_Pending.Clear();
            GameBridge.RefreshAllBinders();
            SetStatus("All entries reverted");
        }

        // ── Persistence ───────────────────────────────────────────────────────

        /// <summary>
        /// Export pending edits as JSON for the YYSRP patcher.
        /// Format: { "table::entry": "new value", ... }
        /// Also saves as yun_overrides.json for auto-load next session.
        /// </summary>
        public void ExportPending()
        {
            if (m_Pending.Count == 0)
            {
                SetStatus("Nothing to export — apply some edits first");
                return;
            }

            try
            {
                Directory.CreateDirectory(SaveDir);

                // pending_edits.json — for YYSRP patcher
                var pendingOut = new Dictionary<string, object>();
                foreach (var kv in m_Pending)
                {
                    var parts = kv.Key.Split(new string[] { "::" }, StringSplitOptions.None);
                    pendingOut[kv.Key] = new
                    {
                        table = parts.Length > 1 ? parts[0] : "",
                        entry = parts.Length > 1 ? parts[1] : parts[0],
                        value = kv.Value,
                    };
                }
                File.WriteAllText(PendingPath,
                    JsonConvert.SerializeObject(pendingOut, Formatting.Indented));

                // yun_overrides.json — flat, for auto-load
                File.WriteAllText(OverridesPath,
                    JsonConvert.SerializeObject(m_Pending, Formatting.Indented));

                SetStatus($"Exported {m_Pending.Count} entries → {SaveDir}");
            }
            catch (Exception ex)
            {
                SetStatus($"Export failed: {ex.Message}");
                Debug.LogError($"YDM StringsEditor export: {ex}");
            }
        }

        /// <summary>
        /// Read yun_overrides.json and apply overrides to memory.
        /// Called once per session on first Draw().
        /// </summary>
        void LoadAndApplyOverrides()
        {
            if (!File.Exists(OverridesPath)) return;

            try
            {
                var dict = JsonConvert.DeserializeObject<Dictionary<string, string>>(
                    File.ReadAllText(OverridesPath));
                if (dict == null) return;

                int applied = 0;
                foreach (var kv in dict)
                {
                    var parts = kv.Key.Split(new string[] { "::" }, StringSplitOptions.None);
                    if (parts.Length != 2) continue;
                    if (GameBridge.SetString(parts[0], parts[1], kv.Value))
                    {
                        m_Pending[kv.Key] = kv.Value;
                        applied++;
                    }
                }

                if (applied > 0)
                {
                    GameBridge.RefreshAllBinders();
                    Debug.Log($"YDM: auto-applied {applied} overrides from yun_overrides.json");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"YDM StringsEditor load overrides: {ex.Message}");
            }
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        static string RowKey(EntryRow r) => $"{r.Table}::{r.Entry}";

        void SetStatus(string msg)
        {
            m_Status     = msg;
            m_StatusTime = Time.realtimeSinceStartup + StatusDuration;
        }
    }
}