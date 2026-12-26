using Cysharp.Threading.Tasks;
using LiveAppCore.Editor.View;
using UnityEditor;

namespace LiveAppCore.Editor
{
    /// <summary>
    /// Rom BUild 관련 Unity Custom Menu
    /// </summary>
    public class RomBuildMenuItem
    {
        private const string MENU_NAME_iOS_BUILD_ONLY = "LiveAppTool/Rom Build/ROM(iOS) Build";
        private const string MENU_NAME_PC_BUILD_ONLY = "LiveAppTool/Rom Build/ROM(PC-Win) Build";
        private const string MENU_NAME_PC_OBS_AGENT_BUILD_ONLY = "LiveAppTool/Rom Build/ROM(PC-Win OBS Agent) Build";


        [MenuItem(MENU_NAME_iOS_BUILD_ONLY, priority = 10)]
        private static void iOSRomBuild()
        {
            RomBuildView.ExecuteRomBuild(BuildTarget.iOS.ToString()).Forget();
        }

        [MenuItem(MENU_NAME_iOS_BUILD_ONLY, true)]
        private static bool iOSRomBuildValidate()
        {
            return CanBuild(BuildTarget.iOS);
        }

        [MenuItem(MENU_NAME_PC_BUILD_ONLY, priority = 11)]
        private static void WindowsRomBuild()
        {
            RomBuildView.ExecuteRomBuild(BuildTarget.StandaloneWindows64.ToString()).Forget();
        }

        [MenuItem(MENU_NAME_PC_BUILD_ONLY, true)]
        private static bool WindowsRomBuildValidate()
        {
            return CanBuild(BuildTarget.StandaloneWindows64);
        }

        [MenuItem(MENU_NAME_PC_OBS_AGENT_BUILD_ONLY, priority = 12)]
        private static void ObsAgentRomBuild()
        {
            RomBuildView.ExecuteObsAgentRomBuild().Forget();
        }

        [MenuItem(MENU_NAME_PC_OBS_AGENT_BUILD_ONLY, true)]
        private static bool ObsAgentRomBuildValidate()
        {
            return CanBuild(BuildTarget.StandaloneWindows64);
        }

        /// <summary>
        /// 현재 활성 플랫폼이 일치하고, Play/컴파일 중이 아닐 때만 메뉴 활성화
        /// </summary>
        private static bool CanBuild(BuildTarget target)
        {
            return EditorUserBuildSettings.activeBuildTarget == target
                && EditorApplication.isPlayingOrWillChangePlaymode == false
                && EditorApplication.isCompiling == false;
        }
    }
}
