using MelonLoader;

[assembly: MelonInfo(typeof(YunDebugMenu.YunDebugMenuMod), "YunDebugMenu", "1.0.1", "Radish")]
[assembly: MelonGame("AllianceArts", "Yunyun_Syndrome")]

namespace YunDebugMenu
{
    public class YunDebugMenuMod : MelonMod
    {
        private DebugMenuPatch m_Menu;

        public override void OnInitializeMelon()
        {
            LoggerInstance.Msg("YunDebugMenu initializing...");

            m_Menu = new DebugMenuPatch();
            m_Menu.Init();

            LoggerInstance.Msg("YunDebugMenu initialized. Press F1 in-game.");
        }

        public override void OnUpdate()
        {
            if (m_Menu == null)
            {
                m_Menu = new DebugMenuPatch();
                m_Menu.Init();
            }

            m_Menu.Update();
        }

        public override void OnGUI()
        {
            if (m_Menu == null)
            {
                m_Menu = new DebugMenuPatch();
                m_Menu.Init();
            }

            m_Menu.OnGUI();
        }

        public override void OnDeinitializeMelon()
        {
            if (m_Menu != null)
                m_Menu.Shutdown();
        }
    }
}
