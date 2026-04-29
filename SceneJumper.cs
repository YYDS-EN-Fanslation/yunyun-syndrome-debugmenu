using System.Collections.Generic;
using UnityEngine;

namespace YunDebugMenu
{
    /// <summary>
    /// Draws the scene-jump tab: list, search, favourites, history.
    /// Owns no styles — receives StyleKit from DebugMenuPatch.
    /// </summary>
    public class SceneJumper
    {
        // ── Public state (read by DebugMenuPatch for footer) ──────────────────
        public int    SceneCount    { get; private set; }
        public bool   HUDReady      => GameBridge.GetHUD() != null;

        // ── Internal state ────────────────────────────────────────────────────
        private StyleKit                m_SK;
        private HashSet<string>         m_Favorites = new HashSet<string>();
        private List<string>            m_History   = new List<string>();
        private bool                    m_ShowFavOnly = false;
        private const int               MaxHistory  = 10;

        // ── Tab data ──────────────────────────────────────────────────────────
        public static readonly string[] TabNames = new string[]
        {
            "Main Story", "Endings", "Mini / Misc", "Conspiracy", "★ Favs", "⟳ History"
        };

        private static readonly string[][] Groups = new string[][]
        {
            // Main Story
            new string[] {
                "YUNYUN_000_Prologue_000",
                "YUNYUN_001_Main_000_000","YUNYUN_001_Main_000_010","YUNYUN_001_Main_000_020","YUNYUN_001_Main_000_030","YUNYUN_001_Main_000_040","YUNYUN_001_Main_000_041","YUNYUN_001_Main_000_042","YUNYUN_001_Main_000_050",
                "YUNYUN_002_Main_000_000","YUNYUN_002_Main_000_010","YUNYUN_002_Main_000_020","YUNYUN_002_Main_000_030","YUNYUN_002_Main_000_040",
                "YUNYUN_003_Main_000_000","YUNYUN_003_Main_000_005","YUNYUN_003_Main_000_010","YUNYUN_003_Main_000_020","YUNYUN_003_Main_000_025","YUNYUN_003_Main_000_030","YUNYUN_003_Main_000_040","YUNYUN_003_Main_000_050","YUNYUN_003_Main_000_060","YUNYUN_003_Main_000_070","YUNYUN_003_Main_000_080",
                "YUNYUN_004_Main_000_080",
                "YUNYUN_005_Main_000_000","YUNYUN_005_Main_000_010","YUNYUN_005_Main_000_020","YUNYUN_005_Main_000_023","YUNYUN_005_Main_000_025","YUNYUN_005_Main_000_027","YUNYUN_005_Main_000_030","YUNYUN_005_Main_000_040","YUNYUN_005_Main_000_050","YUNYUN_005_Main_000_055","YUNYUN_005_Main_000_056","YUNYUN_005_Main_000_057","YUNYUN_005_Main_000_058","YUNYUN_005_Main_000_059","YUNYUN_005_Main_000_060",
                "YUNYUN_006_Epilogue_000",
                "YUNYUN_007_Main_000_010","YUNYUN_007_Main_000_020",
                "YUNYUN_BackupRecovery","YUNYUN_DEMO","YUNYUN_EP",
            },
            // Endings
            new string[] {
                "YUNYUN_999_ED_000_000","YUNYUN_999_ED_010_000","YUNYUN_999_ED_020_000","YUNYUN_999_ED_030_000","YUNYUN_999_ED_040_000","YUNYUN_999_ED_050_000","YUNYUN_999_ED_060_000","YUNYUN_999_ED_070_000","YUNYUN_999_ED_080_000","YUNYUN_999_ED_090_000",
            },
            // Mini Events
            new string[] {
                "YUNYUN_MINI_END_010","YUNYUN_MINI_ITEM_010","YUNYUN_MINI_MAMA_NO","YUNYUN_MINI_MAMA_YES",
                "follower_0001000","follower_0005000","follower_0010000","follower_0050000","follower_0100000","follower_0500000","follower_1000000",
                "qlogos_00","qlogos_01","qlogos_02","qlogos_03","qlogos_04","qlogos_05","qlogos_06","qlogos_07","qlogos_08","qlogos_09","qlogos_monolog",
                "ylogos_01",
            },
            // Conspiracy Theory
            new string[] {
                "conspiracy_theory_001_1","conspiracy_theory_001_2","conspiracy_theory_001_3",
                "conspiracy_theory_002_1","conspiracy_theory_002_2","conspiracy_theory_002_3","conspiracy_theory_002_4",
                "conspiracy_theory_003_1","conspiracy_theory_003_2","conspiracy_theory_003_3",
                "conspiracy_theory_004_1","conspiracy_theory_004_2","conspiracy_theory_004_3",
                "conspiracy_theory_005_1","conspiracy_theory_005_2","conspiracy_theory_005_3",
                "conspiracy_theory_006_1","conspiracy_theory_006_2","conspiracy_theory_006_3",
                "conspiracy_theory_007_1","conspiracy_theory_007_2","conspiracy_theory_007_3",
                "conspiracy_theory_008_1","conspiracy_theory_008_2","conspiracy_theory_008_3",
                "conspiracy_theory_009_1","conspiracy_theory_009_2","conspiracy_theory_009_3","conspiracy_theory_009_4",
                "conspiracy_theory_010_1","conspiracy_theory_010_2","conspiracy_theory_010_3",
                "conspiracy_theory_011_1","conspiracy_theory_011_2","conspiracy_theory_011_3",
                "conspiracy_theory_012_1","conspiracy_theory_012_2","conspiracy_theory_012_3",
                "conspiracy_theory_013_1","conspiracy_theory_013_2","conspiracy_theory_013_3",
                "conspiracy_theory_014_1","conspiracy_theory_014_2","conspiracy_theory_014_3","conspiracy_theory_014_4",
                "conspiracy_theory_015_1","conspiracy_theory_015_2","conspiracy_theory_015_3",
                "conspiracy_theory_017_1","conspiracy_theory_017_2","conspiracy_theory_017_3",
                "conspiracy_theory_018_1","conspiracy_theory_018_2","conspiracy_theory_018_3",
                "conspiracy_theory_019_1","conspiracy_theory_019_2","conspiracy_theory_019_3",
                "conspiracy_theory_020_1","conspiracy_theory_020_2","conspiracy_theory_020_3",
                "conspiracy_theory_021_1","conspiracy_theory_021_2","conspiracy_theory_021_3",
                "conspiracy_theory_022_1","conspiracy_theory_022_2","conspiracy_theory_022_3",
                "conspiracy_theory_023_1","conspiracy_theory_023_2","conspiracy_theory_023_3",
                "conspiracy_theory_024_1","conspiracy_theory_024_2","conspiracy_theory_024_3",
                "conspiracy_theory_026_1","conspiracy_theory_026_2","conspiracy_theory_026_3",
                "conspiracy_theory_102_2","conspiracy_theory_102_3",
                "conspiracy_theory_103_3",
                "conspiracy_theory_104_2","conspiracy_theory_104_3",
            },
        };

        // ── Init ──────────────────────────────────────────────────────────────

        public SceneJumper(StyleKit sk) { m_SK = sk; }

        // ── Draw ──────────────────────────────────────────────────────────────

        /// <summary>
        /// Draw the scene list for the given tab index.
        /// tab 0-3 = content groups, 4 = favs, 5 = history.
        /// search overrides tab when non-empty.
        /// </summary>
        public void Draw(int tab, string search, ref Vector2 scroll, ref bool clearHistoryPressed)
        {
            clearHistoryPressed = false;

            // Fav-only toggle (content tabs only)
            if (string.IsNullOrEmpty(search) && tab < 4)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(2);
                m_ShowFavOnly = GUILayout.Toggle(m_ShowFavOnly, " ★ Show favourites only", m_SK.Header);
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }

            string[] scenarios = BuildList(tab, search);
            SceneCount = scenarios.Length;

            scroll = GUILayout.BeginScrollView(scroll);

            foreach (var path in scenarios)
            {
                bool isFav = m_Favorites.Contains(path);
                GUILayout.BeginHorizontal();

                // Launch
                var style = isFav ? m_SK.BtnPending : m_SK.Btn;
                if (GUILayout.Button(path, style))
                {
                    if (GameBridge.PlayScene(path))
                    {
                        PushHistory(path);
                        // caller (DebugMenuPatch) will close the menu
                    }
                    else
                    {
                        Debug.LogWarning("YDM: HUDScene not found");
                    }
                }

                // Copy
                if (GUILayout.Button("⎘", m_SK.Icon, GUILayout.Width(26), GUILayout.Height(24)))
                    GUIUtility.systemCopyBuffer = path;

                // Favourite
                if (GUILayout.Button(isFav ? "★" : "☆",
                        isFav ? m_SK.IconActive : m_SK.Icon,
                        GUILayout.Width(26), GUILayout.Height(24)))
                {
                    if (isFav) m_Favorites.Remove(path);
                    else       m_Favorites.Add(path);
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.EndScrollView();

            // Clear history button
            if (tab == 5 && m_History.Count > 0)
            {
                GUILayout.Space(4);
                if (GUILayout.Button("Clear history", m_SK.BtnDanger))
                    clearHistoryPressed = true;
                if (clearHistoryPressed)
                    m_History.Clear();
            }
        }

        public int FavCount     => m_Favorites.Count;
        public int HistoryCount => m_History.Count;

        // ── Helpers ───────────────────────────────────────────────────────────

        string[] BuildList(int tab, string search)
        {
            if (!string.IsNullOrEmpty(search))
            {
                var q = search.ToLower();
                var r = new List<string>();
                foreach (var g in Groups)
                    foreach (var s in g)
                        if (s.ToLower().Contains(q)) r.Add(s);
                return r.ToArray();
            }

            if (tab == 4) // Favs
            {
                var f = new List<string>(m_Favorites);
                f.Sort();
                return f.ToArray();
            }

            if (tab == 5) // History
                return m_History.ToArray();

            string[] group = Groups[tab];
            if (!m_ShowFavOnly) return group;

            var filtered = new List<string>();
            foreach (var s in group)
                if (m_Favorites.Contains(s)) filtered.Add(s);
            return filtered.ToArray();
        }

        void PushHistory(string path)
        {
            m_History.Remove(path);
            m_History.Insert(0, path);
            if (m_History.Count > MaxHistory)
                m_History.RemoveAt(m_History.Count - 1);
        }
    }
}
