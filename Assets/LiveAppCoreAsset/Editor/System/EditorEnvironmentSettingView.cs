using LiveAppCore.Editor.Domain;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace LiveAppCore.Editor.View
{
    public class EditorEnvironmentSettingView
    {
        private const string EnvironmentModePath = "LiveAppTool/Environment/Is Stanalone Mode";
        private const string EnvironmentSymbol = EditorSymbolConstValue.LiveAppStandalone;

        private static NamedBuildTarget CurrentTarget
            => NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget));

        [MenuItem(EnvironmentModePath, priority = 0)]
        private static void EnvironmentToggle()
        {
            PlayerSettings.GetScriptingDefineSymbols(CurrentTarget, out string[] defines);
            var list = defines.ToList();

            bool enable = !list.Contains(EnvironmentSymbol);
            if (enable) list.Add(EnvironmentSymbol);
            else list.Remove(EnvironmentSymbol);

            PlayerSettings.SetScriptingDefineSymbols(CurrentTarget, list.ToArray());
            UnityEngine.Debug.Log($"[CheckMode] {EnvironmentSymbol} = {(enable ? "ON" : "OFF")} ({CurrentTarget.TargetName}) ... 재컴파일 시작");
        }

        [MenuItem(EnvironmentModePath, true)]
        private static bool EnvironmentToggleValidate()
        {
            PlayerSettings.GetScriptingDefineSymbols(CurrentTarget, out string[] defines);
            bool isOn = defines.Contains(EnvironmentSymbol);
            Menu.SetChecked(EnvironmentModePath, isOn);

            bool isStandaloneTarget = CurrentTarget.Equals(NamedBuildTarget.Standalone);

            return !EditorApplication.isPlayingOrWillChangePlaymode
                && !EditorApplication.isCompiling
                && (isStandaloneTarget || isOn);
        }
    }
}
