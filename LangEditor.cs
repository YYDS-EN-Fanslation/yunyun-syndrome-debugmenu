using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace YunDebugMenu
{
    /// <summary>
    /// Live .lang file editor for ANovel scenes.
    ///
    /// How it works
    /// ────────────
    /// ANovel loads .lang files via:
    ///   Resources.Load&lt;TextAsset&gt;("ANovel/{name_without_extension}")
    ///
    /// TextAsset in this Unity version stores data natively — there is no
    /// managed m_Script field and text is read-only. You cannot patch a
    /// TextAsset that is already in memory.
    ///
    /// Instead we Harmony-postfix Resources.Load (installed in DebugMenuPatch.Init
    /// via LangResourcePatch). When ANovel requests a .lang asset the postfix
    /// checks LangPatchTable for overrides. If any exist it builds a patched
    /// JSON string and returns new TextAsset(patchedJson) instead of the original.
    ///
    /// The patch fires on every load including scene reloads, so edits take
    /// effect immediately after pressing "↺ Reload scene".
    ///
    /// Workflow
    /// ────────
    ///   1. Open 📜 Lang tab — ref data loads from lang_strings.json automatically
    ///   2. Browse files, click a line, edit in the detail window
    ///   3. Press ✔ Apply to register the patch in LangPatchTable
    ///   4. Press ↺ Reload scene — ANovel reloads and Resources.Load is intercepted
    ///   5. Export saves to lang_overrides.json for next session auto-load
    ///
    /// lang_strings.json search order:
    ///   {dllDir}/lang_strings.json
    ///   {Application.dataPath}/../lang_strings.json
    ///   {Application.persistentDataPath}/YunDebugMenu/lang_strings.json
    /// </summary>
    public class LangEditor
    {
        // ── Public state ──────────────────────────────────────────────────────
        public int FileCount    => m_Files.Count;
        public int PendingCount => LangPatchTable.PatchCount;

        // ── Styles ────────────────────────────────────────────────────────────
        private StyleKit m_SK;

        // ── Reference data from lang_strings.json ─────────────────────────────
        // baseName (no .lang suffix) → LangFile
        private Dictionary<string, LangFile> m_Files = new Dictionary<string, LangFile>();
        private bool m_RefLoaded = false;

        // ── UI state ─────────────────────────────────────────────────────────
        private string    m_FileSearch = "";
        private string    m_LineSearch = "";
        private string    m_LastLineSearch = "";
        private LangFile? m_SelFile    = null;
        private LangLine? m_EditLine   = null;
        private string    m_EditBuf    = "";
        private Vector2   m_FileScroll;
        private Vector2   m_LineScroll;
        private int       m_LinePage   = 0;
        private const int LinePageSize = 50;

        // Detail window
        private Rect    m_DetailRect   = new Rect(580, 50, 520, 480);
        private Vector2 m_DetailScroll;

        // Status
        private string m_Status     = "";
        private float  m_StatusTime = 0f;
        private const float StatusDuration = 4f;

        // Persistence
        private static string SaveDir =>
            Path.Combine(Application.persistentDataPath, "YunDebugMenu");
        private static string OverridesPath =>
            Path.Combine(SaveDir, "lang_overrides.json");
        private static string ExportPath =>
            Path.Combine(SaveDir, "lang_pending.json");

        // ── Init ──────────────────────────────────────────────────────────────

        public LangEditor(StyleKit sk) { m_SK = sk; }

        // ── Draw ──────────────────────────────────────────────────────────────

        public void Draw()
        {
            EnsureRefLoaded();

            GUILayout.Space(2);

            // ── Toolbar ──
            GUILayout.BeginHorizontal();
            GUILayout.Space(2);

            if (GUILayout.Button("Revert all", m_SK.BtnDanger, GUILayout.Width(80), GUILayout.Height(22)))
                RevertAll();

            GUILayout.Space(2);

            if (GUILayout.Button("Export", m_SK.BtnCenter, GUILayout.Width(60), GUILayout.Height(22)))
                ExportPending();

            GUILayout.Space(2);

            if (GUILayout.Button("Load overrides", m_SK.BtnCenter, GUILayout.Width(100), GUILayout.Height(22)))
                LoadOverrides();

            GUILayout.EndHorizontal();

            GUILayout.Space(2);

            // ── Status / info ──
            if (!string.IsNullOrEmpty(m_Status) && Time.realtimeSinceStartup < m_StatusTime)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(4);
                GUILayout.Label(m_Status, m_SK.Header);
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            GUILayout.Space(4);
            GUILayout.Label(
                $"patches: {LangPatchTable.PatchCount}  files: {LangPatchTable.FileCount}  ref: {m_Files.Count}",
                m_SK.Dim);
            GUILayout.EndHorizontal();

            GUILayout.Space(2);

            if (m_Files.Count == 0)
            {
                GUILayout.Label(
                    "  lang_strings.json not found.\n" +
                    "  Place it next to YunDebugMenu.dll to enable browsing.\n" +
                    "  You can still load overrides manually with ⬆ Load overrides.",
                    m_SK.Muted);
                return;
            }

            // ── Split: file list left, line list right ──
            GUILayout.BeginHorizontal();

            DrawFileList();

            GUILayout.Space(4);

            GUILayout.BeginVertical();
            if (m_SelFile == null)
                GUILayout.Label("  ← Select a file", m_SK.Muted);
            else
                DrawLinePanel(m_SelFile);
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
        }

        // ── Detail window (floating) ──────────────────────────────────────────

        public void DrawDetailWindow()
        {
            if (m_EditLine == null || m_SelFile == null) return;
            m_DetailRect = GUI.Window(9996, m_DetailRect, DrawDetailContents, "", m_SK.Win);
            GUI.BringWindowToFront(9996);
        }

        public Rect DetailRect =>
            (m_EditLine != null) ? m_DetailRect : new Rect(-9999, -9999, 0, 0);

        // ── File list ─────────────────────────────────────────────────────────

        void DrawFileList()
        {
            GUILayout.BeginVertical(GUILayout.Width(210));

            GUILayout.Label("FILES", m_SK.Sep);
            m_FileSearch = GUILayout.TextField(m_FileSearch, m_SK.Search, GUILayout.Width(206));
            GUILayout.Space(2);

            string q = m_FileSearch.ToLower();
            m_FileScroll = GUILayout.BeginScrollView(m_FileScroll);

            // Sort: patched files first, then alphabetical
            var keys = new List<string>(m_Files.Keys);
            keys.Sort((a, b) =>
            {
                bool ap = LangPatchTable.HasFile(a);
                bool bp = LangPatchTable.HasFile(b);
                if (ap != bp) return ap ? -1 : 1;
                return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            });

            foreach (var k in keys)
            {
                if (!string.IsNullOrEmpty(q) && !k.ToLower().Contains(q)) continue;

                bool isSelected = m_SelFile == m_Files[k];
                bool hasPatches = LangPatchTable.HasFile(k);

                var style = isSelected ? m_SK.SidebarActive
                          : hasPatches ? m_SK.SidebarPending
                          :              m_SK.Sidebar;

                if (GUILayout.Button(k, style))
                {
                    m_SelFile    = m_Files[k];
                    m_LineSearch = "";
                    m_LineScroll = Vector2.zero;
                    m_EditLine   = null;
                    m_LinePage   = 0;
                }
            }

            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        // ── Line list ─────────────────────────────────────────────────────────

        void DrawLinePanel(LangFile file)
        {
            // Header + search
            GUILayout.BeginHorizontal();
            GUILayout.Label(file.BaseName, m_SK.Header, GUILayout.ExpandWidth(true));
            m_LineSearch = GUILayout.TextField(m_LineSearch, m_SK.Search, GUILayout.Width(180));
            if (GUILayout.Button("✕", m_SK.Icon, GUILayout.Width(20), GUILayout.Height(20)))
            {
                m_LineSearch = "";
                m_LinePage   = 0;
                m_LineScroll = Vector2.zero;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(2);

            // Reset page when search changes
            if (m_LineSearch != m_LastLineSearch)
            {
                m_LinePage       = 0;
                m_LineScroll     = Vector2.zero;
                m_LastLineSearch = m_LineSearch;
            }

            // Build filtered list
            string lineQ = m_LineSearch.ToLower();
            var filtered = new List<LangLine>();
            foreach (var line in file.Lines)
            {
                string current = LangPatchTable.Get(file.BaseName, line.HexKey) ?? line.Translated;
                if (!string.IsNullOrEmpty(lineQ) &&
                    !line.HexKey.Contains(lineQ) &&
                    !current.ToLower().Contains(lineQ) &&
                    !line.Japanese.ToLower().Contains(lineQ))
                    continue;
                filtered.Add(line);
            }

            int totalPages = Mathf.Max(1, Mathf.CeilToInt((float)filtered.Count / LinePageSize));
            m_LinePage = Mathf.Clamp(m_LinePage, 0, totalPages - 1);
            int start = m_LinePage * LinePageSize;
            int end   = Mathf.Min(start + LinePageSize, filtered.Count);

            // Pagination bar
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{filtered.Count}", m_SK.Dim, GUILayout.Width(40));
            GUILayout.FlexibleSpace();
            if (m_LinePage > 0)
                if (GUILayout.Button("◀", m_SK.Icon, GUILayout.Width(20), GUILayout.Height(18)))
                { m_LinePage--; m_LineScroll = Vector2.zero; }
            GUILayout.Label($"{m_LinePage + 1}/{totalPages}", m_SK.Dim, GUILayout.Width(40));
            if (m_LinePage < totalPages - 1)
                if (GUILayout.Button("▶", m_SK.Icon, GUILayout.Width(20), GUILayout.Height(18)))
                { m_LinePage++; m_LineScroll = Vector2.zero; }
            GUILayout.EndHorizontal();
            GUILayout.Space(1);

            m_LineScroll = GUILayout.BeginScrollView(m_LineScroll);

            for (int i = start; i < end; i++)
            {
                var line    = filtered[i];
                string current = LangPatchTable.Get(file.BaseName, line.HexKey) ?? line.Translated;
                bool isPatched = LangPatchTable.Has(file.BaseName, line.HexKey);
                bool isEditing = m_EditLine == line;

                var style = isEditing ? m_SK.BtnActive
                          : isPatched ? m_SK.BtnPending
                          :             m_SK.Btn;

                GUILayout.BeginHorizontal();

                string preview = current.Replace("\n", " ");
                if (preview.Length > 58) preview = preview.Substring(0, 55) + "...";

                if (GUILayout.Button($"[{line.HexKey}]  {preview}", style,
                    GUILayout.Height(22), GUILayout.ExpandWidth(true)))
                {
                    if (isEditing)
                        m_EditLine = null;
                    else
                    {
                        m_EditLine     = line;
                        m_EditBuf      = current;
                        m_DetailScroll = Vector2.zero;
                    }
                }

                if (isPatched)
                {
                    if (GUILayout.Button("↩", m_SK.IconDanger,
                        GUILayout.Width(20), GUILayout.Height(22)))
                    {
                        LangPatchTable.Remove(file.BaseName, line.HexKey);
                        if (m_EditLine == line) m_EditBuf = line.Translated;
                        SetStatus($"Reverted {line.HexKey}");
                    }
                }

                GUILayout.EndHorizontal();
                GUILayout.Space(1);
            }

            GUILayout.EndScrollView();
        }

        // ── Detail window contents ────────────────────────────────────────────

        void DrawDetailContents(int id)
        {
            if (m_EditLine == null || m_SelFile == null) return;

            var line       = m_EditLine;
            var file       = m_SelFile;
            bool isPatched = LangPatchTable.Has(file.BaseName, line.HexKey);
            string stored  = LangPatchTable.Get(file.BaseName, line.HexKey) ?? line.Translated;
            bool isDirty   = m_EditBuf != stored;

            // ── Header card bg ───────────────────────────────────────────────
            Rect winR = new Rect(0, 20, m_DetailRect.width, 62);
            GUI.DrawTexture(winR, m_SK.TexHeaderBg);
            GUI.DrawTexture(new Rect(0, winR.yMax, m_DetailRect.width, 1), m_SK.TexDivider);

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Space(10);
            GUILayout.BeginVertical();
            GUILayout.Label(file.BaseName, m_SK.HeaderKey, GUILayout.Height(20));
            GUILayout.BeginHorizontal();
            GUILayout.Label("key", m_SK.MutedMono, GUILayout.ExpandWidth(false));
            GUILayout.Space(6);
            GUILayout.Label(line.HexKey, m_SK.MutedMono, GUILayout.ExpandWidth(false));
            GUILayout.Space(6);
            if (GUILayout.Button("copy", m_SK.BtnCenter, GUILayout.Width(38), GUILayout.Height(16)))
                GUIUtility.systemCopyBuffer = $"{file.BaseName}::{line.HexKey}";
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("✕", m_SK.Icon, GUILayout.Width(22), GUILayout.Height(22)))
                m_EditLine = null;
            GUILayout.Space(6);
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            // ── Reference fields ─────────────────────────────────────────────
            if (!string.IsNullOrEmpty(line.Japanese))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(10);
                GUILayout.Label("JP", m_SK.Dim, GUILayout.Width(30));
                GUILayout.Label(line.Japanese, m_SK.Muted);
                GUILayout.EndHorizontal();
                GUILayout.Space(2);
            }

            GUILayout.BeginHorizontal();
            GUILayout.Space(10);
            GUILayout.Label("orig", m_SK.Dim, GUILayout.Width(30));
            m_DetailScroll = GUILayout.BeginScrollView(m_DetailScroll, GUILayout.Height(34),
                GUILayout.ExpandWidth(true));
            GUILayout.Label(line.Original, m_SK.Label);
            GUILayout.EndScrollView();
            GUILayout.Space(6);
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label("", m_SK.SepLine);

            // ── Translation label ─────────────────────────────────────────────
            GUILayout.BeginHorizontal();
            GUILayout.Space(10);
            GUILayout.Label("TRANSLATION", isDirty ? m_SK.Header : m_SK.Sep, GUILayout.ExpandWidth(false));
            if (isDirty && !isPatched)
            {
                GUILayout.Space(6);
                GUILayout.Label("●  modified", m_SK.Header, GUILayout.ExpandWidth(false));
            }
            else if (isPatched && !isDirty)
            {
                GUILayout.Space(6);
                GUILayout.Label("✔  applied", m_SK.BtnSuccess, GUILayout.ExpandWidth(false));
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4);

            // ── Textarea ──────────────────────────────────────────────────────
            GUILayout.BeginHorizontal();
            GUILayout.Space(10);
            string newVal = GUILayout.TextArea(m_EditBuf, m_SK.TextArea,
                GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            GUILayout.Space(10);
            GUILayout.EndHorizontal();
            if (newVal != m_EditBuf) m_EditBuf = newVal;

            // ── Footer: char count + state ────────────────────────────────────
            GUILayout.Space(2);
            GUILayout.BeginHorizontal();
            GUILayout.Space(10);
            GUILayout.Label($"{m_EditBuf.Length} chars", m_SK.Dim);
            GUILayout.FlexibleSpace();
            if (isPatched && !isDirty)
                GUILayout.Label("applied ✔", m_SK.Header, GUILayout.ExpandWidth(false));
            else if (isDirty)
                GUILayout.Label("modified", m_SK.Header, GUILayout.ExpandWidth(false));
            else
                GUILayout.Label("unchanged", m_SK.Dim, GUILayout.ExpandWidth(false));
            GUILayout.Space(10);
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label("", m_SK.SepLine);
            GUILayout.Space(4);

            // ── Action row ────────────────────────────────────────────────────
            GUILayout.BeginHorizontal();
            GUILayout.Space(10);
            GUI.enabled = isDirty || !isPatched;
            if (GUILayout.Button("Apply", m_SK.BtnPrimary, GUILayout.Height(26), GUILayout.Width(90)))
            {
                LangPatchTable.Set(file.BaseName, line.HexKey, m_EditBuf);
                SetStatus($"Patched {line.HexKey} — export and repatch to apply");
            }
            GUI.enabled = true;

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Revert", m_SK.BtnDangerOutline, GUILayout.Height(26), GUILayout.Width(70)))
            {
                LangPatchTable.Remove(file.BaseName, line.HexKey);
                m_EditBuf = line.Translated;
                SetStatus($"Reverted {line.HexKey}");
            }
            GUILayout.Space(10);
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUI.DragWindow(new Rect(0, 0, 10000, 26));
        }

        // ── Reload scene ──────────────────────────────────────────────────────

        public void ReloadScene()
        {
            try
            {
                // IScriptEvent is resolved via ServInjector — find it at runtime
                // ServInjector.Resolve<IScriptEvent>() is the path HUDScene uses
                var servInjectorType = Type.GetType("ILib.ServInject.ServInjector, ILib.ServInjector");
                if (servInjectorType == null)
                {
                    SetStatus("Could not find ServInjector type");
                    return;
                }

                var resolveMethod = servInjectorType.GetMethod("Resolve",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (resolveMethod == null)
                {
                    SetStatus("Could not find ServInjector.Resolve");
                    return;
                }

                // Find IScriptEvent type
                var scriptEventType = Type.GetType("App.IScriptEvent, App");
                if (scriptEventType == null)
                {
                    SetStatus("Could not find IScriptEvent type");
                    return;
                }

                var genericResolve = resolveMethod.MakeGenericMethod(scriptEventType);
                object? scriptEvent = genericResolve.Invoke(null, null);
                if (scriptEvent == null)
                {
                    SetStatus("ServInjector returned null for IScriptEvent");
                    return;
                }

                // Walk ScriptEventService fields to find Conductor
                object? conductor = FindFieldByTypeName(scriptEvent, "Conductor");
                if (conductor == null)
                {
                    SetStatus("Could not find Conductor on ScriptEventService");
                    return;
                }

                // Get m_Cache (ResourceCache) from Conductor
                object? cache = FindFieldByName(conductor, "m_Cache");
                if (cache == null)
                {
                    SetStatus("Could not find m_Cache on Conductor");
                    return;
                }

                // Get m_Dic (Dictionary) from ResourceCache
                object? dic = FindFieldByName(cache, "m_Dic");
                if (dic == null)
                {
                    SetStatus("Could not find m_Dic on ResourceCache");
                    return;
                }

                // Only remove cache entries for files we have patches for
                // Clearing everything crashes ANovel mid-scene
                var dicType = dic.GetType();
                // Get the key type from the dictionary
                Type keyType = dicType.GetGenericArguments().Length > 0
                    ? dicType.GetGenericArguments()[0]
                    : typeof(string);

                var removeMethod = dicType.GetMethod("Remove",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance,
                    null, new[] { keyType }, null);
                var keysProperty = dicType.GetProperty("Keys",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

                if (removeMethod == null || keysProperty == null)
                {
                    SetStatus("Could not access dictionary methods");
                    return;
                }

                // Get all patched base names and build the paths ANovel would use
                var patches = LangPatchTable.GetAll();
                var patchedFiles = new HashSet<string>();
                foreach (var kv in patches)
                {
                    int sep = kv.Key.IndexOf("::", StringComparison.Ordinal);
                    if (sep >= 0) patchedFiles.Add(kv.Key.Substring(0, sep));
                }

                // Get current keys and find ones matching our patched files
                var currentKeys = keysProperty.GetValue(dic) as System.Collections.IEnumerable;
                var toRemove = new List<object>();
                if (currentKeys != null)
                {
                    foreach (var key in currentKeys)
                    {
                        string keyStr = key?.ToString() ?? "";
                        foreach (var baseName in patchedFiles)
                        {
                            if (keyStr.Contains(baseName))
                            {
                                toRemove.Add(key);
                                break;
                            }
                        }
                    }
                }

                foreach (var key in toRemove)
                    removeMethod.Invoke(dic, new[] { key });

                SetStatus($"Cache flushed {toRemove.Count} entr(ies) — advance dialogue to apply {LangPatchTable.PatchCount} patch(es)");
                Debug.Log($"YDM: Removed {toRemove.Count} cache entries for {patchedFiles.Count} patched file(s)");
            }
            catch (Exception ex)
            {
                SetStatus($"Flush failed: {ex.Message}");
                Debug.LogWarning($"YDM LangEditor ReloadScene: {ex}");
            }
        }

        // Walk instance fields of obj looking for a field whose type name contains typeName
        static object? FindFieldByTypeName(object obj, string typeName)
        {
            var t = obj.GetType();
            while (t != null)
            {
                foreach (var f in t.GetFields(
                    System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance))
                {
                    if (f.FieldType.Name.Contains(typeName))
                        return f.GetValue(obj);
                }
                t = t.BaseType;
            }
            return null;
        }

        // Walk instance fields of obj looking for an exact field name
        static object? FindFieldByName(object obj, string fieldName)
        {
            var t = obj.GetType();
            while (t != null)
            {
                var f = t.GetField(fieldName,
                    System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance);
                if (f != null) return f.GetValue(obj);
                t = t.BaseType;
            }
            return null;
        }

        // ── Revert all ────────────────────────────────────────────────────────

        void RevertAll()
        {
            LangPatchTable.Clear();
            SetStatus("All lang patches cleared — reload scene to apply");
        }

        // ── Export ────────────────────────────────────────────────────────────

        void ExportPending()
        {
            var all = LangPatchTable.GetAll();
            if (all.Count == 0) { SetStatus("Nothing to export"); return; }
            try
            {
                Directory.CreateDirectory(SaveDir);
                string json = JsonConvert.SerializeObject(all, Formatting.Indented);
                File.WriteAllText(ExportPath,    json, Encoding.UTF8);
                File.WriteAllText(OverridesPath, json, Encoding.UTF8);
                SetStatus($"Exported {all.Count} patch(es) → {SaveDir}");
            }
            catch (Exception ex)
            {
                SetStatus($"Export failed: {ex.Message}");
                Debug.LogError($"YDM LangEditor export: {ex}");
            }
        }

        // ── Load overrides ────────────────────────────────────────────────────

        void LoadOverrides()
        {
            if (!File.Exists(OverridesPath)) { SetStatus("No lang_overrides.json found"); return; }
            try
            {
                var dict = JsonConvert.DeserializeObject<Dictionary<string, string>>(
                    File.ReadAllText(OverridesPath));
                if (dict == null) return;
                int n = 0;
                foreach (var kv in dict)
                {
                    int sep = kv.Key.IndexOf("::", StringComparison.Ordinal);
                    if (sep < 0) continue;
                    LangPatchTable.Set(kv.Key.Substring(0, sep), kv.Key.Substring(sep + 2), kv.Value);
                    n++;
                }
                SetStatus($"Loaded {n} override(s) — reload scene to apply");
            }
            catch (Exception ex)
            {
                SetStatus($"Load failed: {ex.Message}");
            }
        }

        // ── Static auto-load (called from YunDebugMenuMod.OnInitializeMelon) ─

        public static void AutoLoadOverrides()
        {
            string path = Path.Combine(
                Application.persistentDataPath, "YunDebugMenu", "lang_overrides.json");
            if (!File.Exists(path)) return;
            try
            {
                var dict = JsonConvert.DeserializeObject<Dictionary<string, string>>(
                    File.ReadAllText(path));
                if (dict == null) return;
                int n = 0;
                foreach (var kv in dict)
                {
                    int sep = kv.Key.IndexOf("::", StringComparison.Ordinal);
                    if (sep < 0) continue;
                    LangPatchTable.Set(kv.Key.Substring(0, sep), kv.Key.Substring(sep + 2), kv.Value);
                    n++;
                }
                if (n > 0) Debug.Log($"YDM: auto-loaded {n} lang override(s)");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"YDM LangEditor AutoLoadOverrides: {ex.Message}");
            }
        }

        // ── Ref data loader ───────────────────────────────────────────────────

        void EnsureRefLoaded()
        {
            if (m_RefLoaded) return;
            m_RefLoaded = true;

            string dllDir   = Path.GetDirectoryName(
                System.Reflection.Assembly.GetExecutingAssembly().Location) ?? "";
            string gameRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string modsDir  = Path.Combine(gameRoot, "Mods");

            string[] candidates = {
                Path.Combine(dllDir,   "lang_strings.json"),
                Path.Combine(modsDir,  "lang_strings.json"),
                Path.Combine(gameRoot, "lang_strings.json"),
                Path.Combine(Application.persistentDataPath, "YunDebugMenu", "lang_strings.json"),
            };

            string? found = null;
            foreach (var p in candidates)
                if (File.Exists(p)) { found = p; break; }

            if (found == null)
            {
                Debug.Log("YDM LangEditor: lang_strings.json not found");
                return;
            }

            try
            {
                var arr = JArray.Parse(File.ReadAllText(found, Encoding.UTF8));
                int totalLines = 0;

                foreach (var fileEntry in arr)
                {
                    string name = fileEntry["name"]?.ToString() ?? "";
                    if (string.IsNullOrEmpty(name)) continue;

                    string baseName = name.EndsWith(".lang")
                        ? name.Substring(0, name.Length - 5)
                        : name;

                    var linesArr = fileEntry["lines"] as JArray;
                    if (linesArr == null) continue;

                    var file = new LangFile { BaseName = baseName };

                    foreach (var lineEntry in linesArr)
                    {
                        string key = lineEntry["key"]?.ToString() ?? "";
                        if (string.IsNullOrEmpty(key)) continue;
                        file.Lines.Add(new LangLine
                        {
                            HexKey     = key,
                            Japanese   = lineEntry["japanese"]?.ToString()   ?? "",
                            Original   = lineEntry["original"]?.ToString()   ?? "",
                            Translated = lineEntry["translated"]?.ToString() ?? "",
                        });
                        totalLines++;
                    }

                    m_Files[baseName] = file;
                }

                Debug.Log($"YDM LangEditor: {m_Files.Count} files, {totalLines} lines from {found}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"YDM LangEditor EnsureRefLoaded: {ex.Message}");
            }
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        void SetStatus(string msg)
        {
            m_Status     = msg;
            m_StatusTime = Time.realtimeSinceStartup + StatusDuration;
        }

        // ── Data types ────────────────────────────────────────────────────────

        public class LangFile
        {
            public string         BaseName = "";
            public List<LangLine> Lines    = new List<LangLine>();
        }

        public class LangLine
        {
            public string HexKey     = "";
            public string Japanese   = "";
            public string Original   = "";
            public string Translated = "";
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    /// <summary>
    /// Static patch table shared between LangEditor and LangResourcePatch.
    /// All reads/writes happen on the Unity main thread.
    /// </summary>
    // ─────────────────────────────────────────────────────────────────────────
    public static class LangPatchTable
    {
        // "baseName::hexKey" → translated value
        private static readonly Dictionary<string, string> s_Patches
            = new Dictionary<string, string>();

        // baseName → patch count (for HasFile / FileCount)
        private static readonly Dictionary<string, int> s_FileCounts
            = new Dictionary<string, int>();

        public static int PatchCount => s_Patches.Count;
        public static int FileCount  => s_FileCounts.Count;

        public static void Set(string baseName, string hexKey, string value)
        {
            string k   = Key(baseName, hexKey);
            bool isNew = !s_Patches.ContainsKey(k);
            s_Patches[k] = value;
            if (isNew)
                s_FileCounts[baseName] =
                    (s_FileCounts.TryGetValue(baseName, out int c) ? c : 0) + 1;
        }

        public static void Remove(string baseName, string hexKey)
        {
            string k = Key(baseName, hexKey);
            if (!s_Patches.Remove(k)) return;
            if (s_FileCounts.TryGetValue(baseName, out int c))
            {
                if (c <= 1) s_FileCounts.Remove(baseName);
                else        s_FileCounts[baseName] = c - 1;
            }
        }

        public static bool Has(string baseName, string hexKey)
            => s_Patches.ContainsKey(Key(baseName, hexKey));

        public static bool HasFile(string baseName)
            => s_FileCounts.ContainsKey(baseName);

        public static string? Get(string baseName, string hexKey)
            => s_Patches.TryGetValue(Key(baseName, hexKey), out string? v) ? v : null;

        public static void Clear()
        {
            s_Patches.Clear();
            s_FileCounts.Clear();
        }

        public static Dictionary<string, string> GetAll()
            => new Dictionary<string, string>(s_Patches);

        /// <summary>
        /// Apply all patches for baseName onto originalJson.
        /// Returns patched JSON string, or null if nothing changed.
        /// </summary>
        public static string? BuildPatchedJson(string baseName, string originalJson)
        {
            if (!HasFile(baseName)) return null;
            try
            {
                var jobj    = JObject.Parse(originalJson);
                var keysArr = jobj["Keys"] as JArray;
                var listArr = jobj["List"] as JArray;
                if (keysArr == null || listArr == null) return null;

                bool anyChange = false;
                foreach (var item in listArr)
                {
                    if ((item["Language"]?.ToString() ?? "").ToLower() != "en") continue;
                    var linesArr = item["Lines"] as JArray;
                    if (linesArr == null) break;

                    for (int i = 0; i < keysArr.Count && i < linesArr.Count; i++)
                    {
                        string hexKey = keysArr[i]?.ToString() ?? "";
                        string? patch = Get(baseName, hexKey);
                        if (patch != null)
                        {
                            linesArr[i] = patch;
                            anyChange   = true;
                        }
                    }
                    break;
                }
                return anyChange ? jobj.ToString(Formatting.None) : null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"YDM LangPatchTable.BuildPatchedJson({baseName}): {ex.Message}");
                return null;
            }
        }

        static string Key(string baseName, string hexKey) => $"{baseName}::{hexKey}";
    }

    // ─────────────────────────────────────────────────────────────────────────
    /// <summary>
    /// Harmony postfix on Resources.Load(string, Type).
    ///
    /// Installed by DebugMenuPatch.Init() on the generic Resources.Load overload
    /// that ANovel uses. When path starts with "ANovel/" and LangPatchTable has
    /// patches for that file, constructs a new TextAsset(patchedJson) and
    /// replaces __result with it.
    ///
    /// We postfix rather than prefix so we always have the real asset's JSON
    /// available to patch against — we never have to reconstruct it from scratch.
    /// </summary>
    // ─────────────────────────────────────────────────────────────────────────
    public static class LangResourcePatch
    {
        private const string ANovelLangRoot = "ANovel/";

        public static void Postfix(string path, ref UnityEngine.Object __result)
        {
            try
            {
                if (__result == null) return;
                if (string.IsNullOrEmpty(path)) return;
                if (!path.StartsWith(ANovelLangRoot, StringComparison.OrdinalIgnoreCase))
                    return;

                // Only intercept TextAsset results
                var original = __result as TextAsset;
                if (original == null) return;

                // Derive base name: strip "ANovel/" prefix and ".lang" extension if present
                string baseName = path.Substring(ANovelLangRoot.Length);
                int dot = baseName.LastIndexOf('.');
                if (dot >= 0) baseName = baseName.Substring(0, dot);

                if (!LangPatchTable.HasFile(baseName)) return;

                string originalJson = original.text;
                if (string.IsNullOrEmpty(originalJson)) return;

                string? patched = LangPatchTable.BuildPatchedJson(baseName, originalJson);
                if (patched == null) return;

                // TextAsset(string) constructor exists but in Unity 6 the internal
                // storage is byte-based. Use reflection to set m_Script directly.
                var ta = new TextAsset(patched);
                var scriptField = typeof(TextAsset).GetField("m_Script",
                    System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance);
                if (scriptField != null)
                    scriptField.SetValue(ta, patched);

                __result = ta;
                Debug.Log($"YDM LangResourcePatch: injected {baseName} " +
                          $"({LangPatchTable.PatchCount} patch(es))");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"YDM LangResourcePatch.Postfix({path}): {ex.Message}");
            }
        }
    }
}
