using System.Reflection;
using UnityEngine;

namespace YunDebugMenu
{
    public class DebugMenuPatch
    {
        // ── Static flag (read by InputUtilPatch) ──────────────────────────────
        public static bool MenuOpen = false;

        // ── Lifecycle ─────────────────────────────────────────────────────────
        private bool m_Show        = false;
        private bool m_Initialized = false;

        // ── Window geometry ───────────────────────────────────────────────────
        private Rect m_WinRect = new Rect(50, 50, 560, 640);

        // ── Harmony ───────────────────────────────────────────────────────────
        private HarmonyLib.Harmony m_Harmony;

        // ── Subsystems ────────────────────────────────────────────────────────
        private StyleKit      m_SK;
        private SceneJumper   m_SceneJumper;
        private StringsEditor m_StringsEditor;
        private LangEditor    m_LangEditor;

        // ── Top-level tabs ────────────────────────────────────────────────────
        // Tab 0 = Scenes  |  Tab 1 = Strings  |  Tab 2 = Lang
        private int    m_TopTab    = 0;
        private static readonly string[] k_TopTabs = { "🎬 Scenes", "✎ Strings", "📜 Lang" };

        // ── Scene tab state ───────────────────────────────────────────────────
        // SceneJumper sub-tabs: 0-3 = content groups, 4 = Favs, 5 = History
        private int     m_SceneTab    = 0;
        private string  m_SceneSearch = "";
        private Vector2 m_SceneScroll;

        // ── Init ──────────────────────────────────────────────────────────────

        public void Init()
        {
            if (m_Initialized) return;
            m_Initialized = true;

            Debug.Log("YDM: Init");

            // KeyRegistry — load keys.json so m_Id resolution works everywhere
            KeyRegistry.EnsureLoaded();

            // Harmony — suppress game input while menu is open
            try
            {
                m_Harmony = new HarmonyLib.Harmony("com.yunyun.debugmenu");

                var inputPrefix = typeof(InputUtilPatch).GetMethod(
                    nameof(InputUtilPatch.Prefix),
                    BindingFlags.Public | BindingFlags.Static);

                foreach (var method in typeof(App.InputUtil).GetMethods(
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
                {
                    if (method.ReturnType != typeof(bool)) continue;
                    string name = method.Name.ToLowerInvariant();
                    if (name.Contains("click")   ||
                        name.Contains("submit")  ||
                        name.Contains("decide")  ||
                        name.Contains("next")    ||
                        name.Contains("advance"))
                    {
                        m_Harmony.Patch(method, new HarmonyLib.HarmonyMethod(inputPrefix));
                        Debug.Log($"YDM patched: {method.Name}");
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"YDM: Harmony failed: {ex}");
            }

            // NOTE: StyleKit, SceneJumper, StringsEditor are created lazily in
            // EnsureSubsystems(), called from OnGUI, because GUIStyle construction
            // requires an active GUI skin (GUI.skin) which is only valid during OnGUI.
        }

        // ── Lazy subsystem init (OnGUI-safe) ──────────────────────────────────

        private void EnsureSubsystems()
        {
            if (m_SK != null) return;

            m_SK = new StyleKit();
            m_SK.EnsureInit();                     // safe — we are inside OnGUI

            m_SceneJumper   = new SceneJumper(m_SK);
            m_StringsEditor = new StringsEditor(m_SK);
            m_LangEditor    = new LangEditor(m_SK);
        }

        // ── Update ────────────────────────────────────────────────────────────

        public void Update()
        {
            if (!m_Initialized) Init();

            if (Input.GetKeyDown(KeyCode.F1))
                m_Show = !m_Show;

            MenuOpen = m_Show;
        }

        // ── OnGUI ─────────────────────────────────────────────────────────────

        public void OnGUI()
        {
            if (!m_Initialized) Init();
            if (!m_Show) return;

            // Subsystems require a valid GUI skin — init here, not in Init().
            EnsureSubsystems();

            GUI.depth = -200;

            m_WinRect = GUI.Window(
                9999,
                m_WinRect,
                DrawWindow,
                "",
                m_SK.Win);

            // Draw the floating detail window from StringsEditor (if any row is open)
            m_StringsEditor.DrawDetailWindow();

            // Draw the floating detail window from LangEditor (if any line is open)
            m_LangEditor.DrawDetailWindow();

            // Swallow MouseDown events that land on our windows
            Event e = Event.current;
            if (e != null && e.type == EventType.MouseDown)
            {
                bool overDetail1 = m_StringsEditor.DetailRect.Contains(e.mousePosition);
                bool overDetail2 = m_LangEditor.DetailRect.Contains(e.mousePosition);
                if (m_WinRect.Contains(e.mousePosition) || overDetail1 || overDetail2)
                    e.Use();
            }
        }

        // ── DrawWindow ────────────────────────────────────────────────────────

        private void DrawWindow(int id)
        {
            // ── Tab bar / toolbar ──
            GUILayout.BeginHorizontal();
            GUILayout.Space(2);

            for (int i = 0; i < k_TopTabs.Length; i++)
            {
                var style = (i == m_TopTab) ? m_SK.TabActive : m_SK.Tab;
                if (GUILayout.Button(k_TopTabs[i], style, GUILayout.Height(22)))
                    m_TopTab = i;
            }

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("⟳ Refresh", m_SK.BtnCenter, GUILayout.Width(68), GUILayout.Height(22)))
                m_StringsEditor.ScanScene();

            GUILayout.Space(2);

            if (GUILayout.Button("↓ Export All", m_SK.BtnCenter, GUILayout.Width(80), GUILayout.Height(22)))
                m_StringsEditor.ExportPending();

            GUILayout.Space(4);

            if (GUILayout.Button("✕", m_SK.Icon, GUILayout.Width(22), GUILayout.Height(22)))
                m_Show = false;

            GUILayout.Space(2);
            GUILayout.EndHorizontal();

            GUILayout.Space(2);

            // ── Tab content ──
            switch (m_TopTab)
            {
                case 0: DrawScenesTab();  break;
                case 1: DrawStringsTab(); break;
                case 2: DrawLangTab();    break;
            }

            // ── Footer ──
            DrawFooter();

            GUI.DragWindow(new Rect(0, 0, m_WinRect.width, 20));
        }

        // ── Scenes tab ────────────────────────────────────────────────────────

        private void DrawScenesTab()
        {
            // Sub-tab bar
            GUILayout.BeginHorizontal();
            GUILayout.Space(2);
            for (int i = 0; i < SceneJumper.TabNames.Length; i++)
            {
                var style = (i == m_SceneTab) ? m_SK.TabActive : m_SK.Tab;
                if (GUILayout.Button(SceneJumper.TabNames[i], style, GUILayout.Height(20)))
                {
                    m_SceneTab    = i;
                    m_SceneScroll = Vector2.zero;
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(3);

            // Search bar
            GUILayout.BeginHorizontal();
            GUILayout.Space(2);
            string newSearch = GUILayout.TextField(m_SceneSearch, m_SK.Search);
            if (newSearch != m_SceneSearch)
            {
                m_SceneSearch = newSearch;
                m_SceneScroll = Vector2.zero;
            }
            if (GUILayout.Button("✕", m_SK.Icon, GUILayout.Width(22), GUILayout.Height(22)))
            {
                m_SceneSearch = "";
                m_SceneScroll = Vector2.zero;
            }
            GUILayout.Space(2);
            GUILayout.EndHorizontal();

            if (!m_SceneJumper.HUDReady)
            {
                GUILayout.Space(2);
                GUILayout.BeginHorizontal();
                GUILayout.Space(4);
                GUILayout.Label("⚠  HUDScene not ready", m_SK.Header);
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(2);

            bool clearHistoryPressed = false;
            m_SceneJumper.Draw(
                m_SceneTab,
                m_SceneSearch,
                ref m_SceneScroll,
                ref clearHistoryPressed);
        }

        // ── Strings tab ───────────────────────────────────────────────────────

        private void DrawStringsTab()
        {
            // StringsEditor is fully self-contained: owns its own scroll, toolbar,
            // detail window, search, manual entry, and key-search panel.
            // EnsureOverridesLoaded() is called inside Draw() on first call.
            m_StringsEditor.Draw();
        }

        // ── Lang tab ──────────────────────────────────────────────────────────

        private void DrawLangTab()
        {
            // LangEditor handles ANovel .lang TextAsset files — completely
            // separate from Unity Localization. Scan after navigating to a scene
            // so the assets are loaded in memory.
            m_LangEditor.Draw();
        }

        // ── Footer ────────────────────────────────────────────────────────────

        private void DrawFooter()
        {
            GUILayout.Space(3);
            GUILayout.BeginHorizontal();

            if (m_TopTab == 0)
                GUILayout.Label(
                    $"Scenes: {m_SceneJumper.SceneCount}  ★ {m_SceneJumper.FavCount}  ⟳ {m_SceneJumper.HistoryCount}",
                    m_SK.Dim);

            if (m_TopTab == 1)
                GUILayout.Label(
                    $"Edited: {m_StringsEditor.PendingCount}  |  Keys: {KeyRegistry.TotalKeys}",
                    m_SK.Dim);

            if (m_TopTab == 2)
                GUILayout.Label(
                    $"Files: {m_LangEditor.FileCount}  |  Edited: {m_LangEditor.PendingCount}",
                    m_SK.Dim);

            GUILayout.FlexibleSpace();
            GUILayout.Label("F1", m_SK.Dim);
            GUILayout.EndHorizontal();
        }

        // ── Shutdown ──────────────────────────────────────────────────────────

        public void Shutdown()
        {
            if (m_Harmony != null)
            {
                try { m_Harmony.UnpatchSelf(); }
                catch (System.Exception ex) { Debug.LogWarning($"YDM: Harmony unpatch failed: {ex.Message}"); }
            }

            Debug.Log("YDM: Shutdown");
        }
    }

    // ── Harmony patch — suppresses game input while menu is open ─────────────

    public static class InputUtilPatch
    {
        public static bool Prefix(ref bool __result)
        {
            if (!DebugMenuPatch.MenuOpen)
                return true;   // run original

            __result = false;
            return false;      // skip original, return false to caller
        }
    }
}