using UnityEngine;

namespace YunDebugMenu
{
    public class StyleKit
    {
        // ── Palette ──────────────────────────────────────────────────────────
        public static readonly Color C_BG         = new Color(0.04f, 0.03f, 0.07f, 0.98f);
        public static readonly Color C_BG2        = new Color(0.07f, 0.05f, 0.12f, 1.00f); // panel bg
        public static readonly Color C_BG3        = new Color(0.10f, 0.07f, 0.16f, 1.00f); // card bg
        public static readonly Color C_BTN        = new Color(0.11f, 0.07f, 0.17f, 1.00f);
        public static readonly Color C_BTN_HOV    = new Color(0.20f, 0.12f, 0.30f, 1.00f);
        public static readonly Color C_TAB        = new Color(0.09f, 0.06f, 0.13f, 1.00f);
        public static readonly Color C_TAB_ACT    = new Color(0.43f, 0.11f, 0.70f, 1.00f);
        public static readonly Color C_SEL        = new Color(0.30f, 0.08f, 0.50f, 1.00f); // strong list selection
        public static readonly Color C_ICON       = new Color(0.15f, 0.08f, 0.22f, 1.00f);
        public static readonly Color C_ICON_HOV   = new Color(0.28f, 0.11f, 0.42f, 1.00f);
        public static readonly Color C_FIELD      = new Color(0.05f, 0.03f, 0.09f, 1.00f); // darker field bg
        public static readonly Color C_FIELD_FOC  = new Color(0.07f, 0.05f, 0.13f, 1.00f);
        public static readonly Color C_DANGER     = new Color(0.30f, 0.06f, 0.09f, 1.00f);
        public static readonly Color C_DANGER_HOV = new Color(0.48f, 0.10f, 0.14f, 1.00f);
        public static readonly Color C_SUCCESS    = new Color(0.06f, 0.26f, 0.10f, 1.00f);
        public static readonly Color C_SUCCESS_HOV= new Color(0.09f, 0.38f, 0.14f, 1.00f);
        public static readonly Color C_PENDING    = new Color(0.26f, 0.16f, 0.02f, 1.00f);
        public static readonly Color C_ROW_ALT    = new Color(0.08f, 0.06f, 0.12f, 1.00f);
        public static readonly Color C_ACCENT     = new Color(0.50f, 0.10f, 0.80f, 1.00f);
        public static readonly Color C_DIVIDER    = new Color(0.18f, 0.12f, 0.28f, 1.00f); // section divider
        public static readonly Color C_STRIP_SEL  = new Color(0.55f, 0.15f, 0.90f, 1.00f); // left accent strip selected
        public static readonly Color C_STRIP_PEND = new Color(0.70f, 0.45f, 0.00f, 1.00f); // left accent strip pending
        public static readonly Color C_HEADER_BG  = new Color(0.06f, 0.04f, 0.10f, 1.00f); // detail header bg
        public static readonly Color C_FOOTER_BG  = new Color(0.06f, 0.04f, 0.10f, 1.00f); // status strip bg
        public static readonly Color C_TEXTAREA_BG = new Color(0.03f, 0.02f, 0.06f, 1.00f);// textarea bg, darkest

        public static readonly Color T_TITLE   = new Color(0.90f, 0.60f, 1.00f);
        public static readonly Color T_BTN     = new Color(0.88f, 0.82f, 1.00f);
        public static readonly Color T_TAB     = new Color(0.62f, 0.52f, 0.82f);
        public static readonly Color T_ICON    = new Color(0.72f, 0.52f, 1.00f);
        public static readonly Color T_HEADER  = new Color(0.78f, 0.48f, 1.00f);
        public static readonly Color T_DANGER  = new Color(1.00f, 0.52f, 0.52f);
        public static readonly Color T_SUCCESS = new Color(0.52f, 1.00f, 0.62f);
        public static readonly Color T_PENDING = new Color(1.00f, 0.88f, 0.38f);
        public static readonly Color T_MUTED   = new Color(0.48f, 0.44f, 0.58f);
        public static readonly Color T_DIM     = new Color(0.35f, 0.30f, 0.45f);
        public static readonly Color T_BRIGHT  = new Color(1.00f, 0.95f, 1.00f);

        // ── Cached solid textures for DrawTexture calls ───────────────────────
        public Texture2D TexDivider;
        public Texture2D TexHeaderBg;
        public Texture2D TexFooterBg;
        public Texture2D TexFieldBg;
        public Texture2D TexCardBg;
        public Texture2D TexStripSel;
        public Texture2D TexStripPend;
        public Texture2D TexStripNone;
        public Texture2D TexSelBg;
        public Texture2D TexTextareaBg;

        // ── Styles ───────────────────────────────────────────────────────────
        public GUIStyle Win;
        public GUIStyle Btn;
        public GUIStyle BtnCenter;
        public GUIStyle BtnActive;
        public GUIStyle BtnDanger;
        public GUIStyle BtnDangerOutline;
        public GUIStyle BtnSuccess;
        public GUIStyle BtnPending;
        public GUIStyle BtnPrimary;
        public GUIStyle BtnAlt;
        public GUIStyle Tab;
        public GUIStyle TabActive;
        public GUIStyle Icon;
        public GUIStyle IconActive;
        public GUIStyle IconDanger;
        public GUIStyle Search;
        public GUIStyle TextArea;
        public GUIStyle Header;
        public GUIStyle HeaderLarge;
        public GUIStyle HeaderKey;    // large mono key display
        public GUIStyle Muted;
        public GUIStyle MutedMono;    // mono muted — for hex keys, m_Id
        public GUIStyle Dim;
        public GUIStyle Label;
        public GUIStyle LabelBright;
        public GUIStyle Sidebar;
        public GUIStyle SidebarActive;
        public GUIStyle SidebarPending;
        public GUIStyle Badge;
        public GUIStyle Pill;
        public GUIStyle Sep;
        public GUIStyle SepLine;      // horizontal rule style (empty label with bg)
        public GUIStyle RowBtn;       // list row — transparent bg, left text
        public GUIStyle RowBtnActive; // list row selected
        public GUIStyle RowBtnPend;   // list row pending/modified

        private bool m_Init = false;

        public void EnsureInit()
        {
            if (m_Init) return;
            m_Init = true;
            Build();
        }

        void Build()
        {
            // ── Cached textures ──
            TexDivider    = Tex(C_DIVIDER);
            TexHeaderBg   = Tex(C_HEADER_BG);
            TexFooterBg   = Tex(C_FOOTER_BG);
            TexFieldBg    = Tex(C_FIELD);
            TexCardBg     = Tex(C_BG3);
            TexStripSel   = Tex(C_STRIP_SEL);
            TexStripPend  = Tex(C_STRIP_PEND);
            TexStripNone  = Tex(new Color(0, 0, 0, 0));
            TexSelBg      = Tex(C_SEL);
            TexTextareaBg = Tex(C_TEXTAREA_BG);

            // ── Window ──
            Win = new GUIStyle(GUI.skin.window);
            Win.normal.background   = Tex(C_BG);
            Win.onNormal.background = Win.normal.background;
            Win.normal.textColor    = T_TITLE;
            Win.fontStyle           = FontStyle.Bold;
            Win.fontSize            = 13;
            Win.padding             = new RectOffset(6, 6, 22, 6);

            // ── Standard button ──
            Btn = new GUIStyle(GUI.skin.button);
            Btn.normal.background = Tex(C_BTN);
            Btn.hover.background  = Tex(C_BTN_HOV);
            Btn.active.background = Tex(C_SEL);
            Btn.normal.textColor  = T_BTN;
            Btn.hover.textColor   = T_BRIGHT;
            Btn.alignment         = TextAnchor.MiddleLeft;
            Btn.padding           = new RectOffset(8, 6, 3, 3);
            Btn.fontSize          = 11;
            Btn.margin            = new RectOffset(0, 0, 1, 1);

            BtnCenter = new GUIStyle(Btn);
            BtnCenter.alignment = TextAnchor.MiddleCenter;

            BtnAlt = new GUIStyle(Btn);
            BtnAlt.normal.background = Tex(C_ROW_ALT);
            BtnAlt.hover.background  = Tex(C_BTN_HOV);

            // ── Row buttons — transparent bg, text only ──
            RowBtn = new GUIStyle(Btn);
            RowBtn.normal.background = Tex(C_BG2);
            RowBtn.hover.background  = Tex(C_BG3);
            RowBtn.active.background = Tex(C_SEL);
            RowBtn.alignment         = TextAnchor.MiddleLeft;
            RowBtn.padding           = new RectOffset(10, 6, 0, 0);
            RowBtn.fontSize          = 11;
            RowBtn.margin            = new RectOffset(0, 0, 0, 1);

            RowBtnActive = new GUIStyle(RowBtn);
            RowBtnActive.normal.background = Tex(C_SEL);
            RowBtnActive.hover.background  = Tex(C_SEL);
            RowBtnActive.normal.textColor  = T_BRIGHT;
            RowBtnActive.fontStyle         = FontStyle.Bold;

            RowBtnPend = new GUIStyle(RowBtn);
            RowBtnPend.normal.background = Tex(new Color(0.18f, 0.10f, 0.02f, 1f));
            RowBtnPend.hover.background  = Tex(new Color(0.24f, 0.14f, 0.03f, 1f));
            RowBtnPend.normal.textColor  = T_PENDING;

            BtnActive = new GUIStyle(Btn);
            BtnActive.normal.background = Tex(C_SEL);
            BtnActive.hover.background  = Tex(new Color(0.38f, 0.10f, 0.60f, 1f));
            BtnActive.normal.textColor  = T_BRIGHT;
            BtnActive.fontStyle         = FontStyle.Bold;
            BtnActive.alignment         = TextAnchor.MiddleLeft;

            BtnDanger = new GUIStyle(Btn);
            BtnDanger.normal.background = Tex(C_DANGER);
            BtnDanger.hover.background  = Tex(C_DANGER_HOV);
            BtnDanger.normal.textColor  = T_DANGER;
            BtnDanger.alignment         = TextAnchor.MiddleCenter;

            BtnDangerOutline = new GUIStyle(Btn);
            BtnDangerOutline.normal.background = Tex(new Color(0.20f, 0.04f, 0.06f, 1f));
            BtnDangerOutline.hover.background  = Tex(C_DANGER);
            BtnDangerOutline.normal.textColor  = T_DANGER;
            BtnDangerOutline.hover.textColor   = T_BRIGHT;
            BtnDangerOutline.alignment         = TextAnchor.MiddleCenter;

            BtnSuccess = new GUIStyle(Btn);
            BtnSuccess.normal.background = Tex(C_SUCCESS);
            BtnSuccess.hover.background  = Tex(C_SUCCESS_HOV);
            BtnSuccess.normal.textColor  = T_SUCCESS;
            BtnSuccess.alignment         = TextAnchor.MiddleCenter;
            BtnSuccess.fontStyle         = FontStyle.Bold;

            BtnPending = new GUIStyle(Btn);
            BtnPending.normal.background = Tex(C_PENDING);
            BtnPending.hover.background  = Tex(new Color(0.38f, 0.26f, 0.05f, 1f));
            BtnPending.normal.textColor  = T_PENDING;

            BtnPrimary = new GUIStyle(Btn);
            BtnPrimary.normal.background = Tex(C_TAB_ACT);
            BtnPrimary.hover.background  = Tex(new Color(0.55f, 0.18f, 0.82f, 1f));
            BtnPrimary.active.background = Tex(new Color(0.65f, 0.22f, 0.90f, 1f));
            BtnPrimary.normal.textColor  = T_BRIGHT;
            BtnPrimary.hover.textColor   = Color.white;
            BtnPrimary.fontStyle         = FontStyle.Bold;
            BtnPrimary.alignment         = TextAnchor.MiddleCenter;

            // ── Tabs ──
            Tab = new GUIStyle(GUI.skin.button);
            Tab.normal.background = Tex(C_TAB);
            Tab.hover.background  = Tex(C_BTN_HOV);
            Tab.normal.textColor  = T_TAB;
            Tab.hover.textColor   = T_BTN;
            Tab.fontSize          = 11;
            Tab.fontStyle         = FontStyle.Bold;
            Tab.padding           = new RectOffset(10, 10, 5, 5);
            Tab.margin            = new RectOffset(0, 2, 0, 0);

            TabActive = new GUIStyle(Tab);
            TabActive.normal.background = Tex(C_TAB_ACT);
            TabActive.hover.background  = Tex(C_TAB_ACT);
            TabActive.normal.textColor  = T_BRIGHT;

            // ── Icons ──
            Icon = new GUIStyle(GUI.skin.button);
            Icon.normal.background = Tex(C_ICON);
            Icon.hover.background  = Tex(C_ICON_HOV);
            Icon.normal.textColor  = T_ICON;
            Icon.hover.textColor   = T_BRIGHT;
            Icon.alignment         = TextAnchor.MiddleCenter;
            Icon.padding           = new RectOffset(0, 0, 0, 0);
            Icon.fontSize          = 12;
            Icon.margin            = new RectOffset(2, 2, 1, 1);

            IconActive = new GUIStyle(Icon);
            IconActive.normal.background = Tex(C_TAB_ACT);
            IconActive.normal.textColor  = T_BRIGHT;

            IconDanger = new GUIStyle(Icon);
            IconDanger.normal.background = Tex(C_DANGER);
            IconDanger.hover.background  = Tex(C_DANGER_HOV);
            IconDanger.normal.textColor  = T_DANGER;

            // ── Sidebar ──
            Sidebar = new GUIStyle(GUI.skin.button);
            Sidebar.normal.background = Tex(C_BG2);
            Sidebar.hover.background  = Tex(C_BG3);
            Sidebar.normal.textColor  = T_TAB;
            Sidebar.hover.textColor   = T_BTN;
            Sidebar.alignment         = TextAnchor.MiddleLeft;
            Sidebar.padding           = new RectOffset(10, 4, 4, 4);
            Sidebar.fontSize          = 10;
            Sidebar.margin            = new RectOffset(0, 0, 0, 1);

            SidebarActive = new GUIStyle(Sidebar);
            SidebarActive.normal.background = Tex(C_SEL);
            SidebarActive.hover.background  = Tex(C_SEL);
            SidebarActive.normal.textColor  = T_BRIGHT;
            SidebarActive.fontStyle         = FontStyle.Bold;

            SidebarPending = new GUIStyle(Sidebar);
            SidebarPending.normal.background = Tex(new Color(0.18f, 0.10f, 0.02f, 1f));
            SidebarPending.hover.background  = Tex(new Color(0.24f, 0.14f, 0.03f, 1f));
            SidebarPending.normal.textColor  = T_PENDING;

            // ── Fields ──
            Search = new GUIStyle(GUI.skin.textField);
            Search.normal.background  = Tex(C_FIELD);
            Search.focused.background = Tex(C_FIELD_FOC);
            Search.normal.textColor   = T_BTN;
            Search.focused.textColor  = T_BRIGHT;
            Search.fontSize           = 11;
            Search.padding            = new RectOffset(8, 8, 5, 5);

            TextArea = new GUIStyle(GUI.skin.textArea);
            TextArea.normal.background  = Tex(C_TEXTAREA_BG);
            TextArea.focused.background = Tex(C_FIELD);
            TextArea.normal.textColor   = T_BTN;
            TextArea.focused.textColor  = T_BRIGHT;
            TextArea.fontSize           = 12;
            TextArea.padding            = new RectOffset(10, 10, 8, 8);
            TextArea.wordWrap           = true;

            // ── Labels ──
            Header = new GUIStyle(GUI.skin.label);
            Header.normal.textColor = T_HEADER;
            Header.fontSize         = 10;
            Header.fontStyle        = FontStyle.Bold;

            HeaderLarge = new GUIStyle(GUI.skin.label);
            HeaderLarge.normal.textColor = T_TITLE;
            HeaderLarge.fontSize         = 14;
            HeaderLarge.fontStyle        = FontStyle.Bold;

            HeaderKey = new GUIStyle(GUI.skin.label);
            HeaderKey.normal.textColor = T_BRIGHT;
            HeaderKey.fontSize         = 13;
            HeaderKey.fontStyle        = FontStyle.Bold;

            Muted = new GUIStyle(GUI.skin.label);
            Muted.normal.textColor = T_MUTED;
            Muted.fontSize         = 10;
            Muted.wordWrap         = true;

            MutedMono = new GUIStyle(GUI.skin.label);
            MutedMono.normal.textColor = T_DIM;
            MutedMono.fontSize         = 9;

            Dim = new GUIStyle(GUI.skin.label);
            Dim.normal.textColor = T_DIM;
            Dim.fontSize         = 9;

            Label = new GUIStyle(GUI.skin.label);
            Label.normal.textColor = T_BTN;
            Label.fontSize         = 11;
            Label.wordWrap         = true;

            LabelBright = new GUIStyle(GUI.skin.label);
            LabelBright.normal.textColor = T_BRIGHT;
            LabelBright.fontSize         = 11;
            LabelBright.fontStyle        = FontStyle.Bold;

            Badge = new GUIStyle(GUI.skin.label);
            Badge.normal.textColor = T_DIM;
            Badge.fontSize         = 9;
            Badge.alignment        = TextAnchor.MiddleRight;
            Badge.padding          = new RectOffset(0, 4, 0, 0);

            Pill = new GUIStyle(GUI.skin.box);
            Pill.normal.background = Tex(new Color(0.28f, 0.10f, 0.45f, 1f));
            Pill.normal.textColor  = T_ICON;
            Pill.fontSize          = 9;
            Pill.alignment         = TextAnchor.MiddleCenter;
            Pill.padding           = new RectOffset(4, 4, 1, 1);
            Pill.margin            = new RectOffset(2, 2, 2, 2);

            Sep = new GUIStyle(GUI.skin.label);
            Sep.normal.textColor = T_DIM;
            Sep.fontSize         = 8;
            Sep.fontStyle        = FontStyle.Bold;

            SepLine = new GUIStyle(GUI.skin.label);
            SepLine.normal.background = Tex(C_DIVIDER);
            SepLine.normal.textColor  = new Color(0, 0, 0, 0);
            SepLine.fixedHeight       = 1;
            SepLine.stretchWidth      = true;
            SepLine.margin            = new RectOffset(0, 0, 4, 4);
        }

        public static Texture2D Tex(Color c)
        {
            var t = new Texture2D(2, 2);
            t.SetPixels(new Color[] { c, c, c, c });
            t.Apply();
            return t;
        }
    }
}
