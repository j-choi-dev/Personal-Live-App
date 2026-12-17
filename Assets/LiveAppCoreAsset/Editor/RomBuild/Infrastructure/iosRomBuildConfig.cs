using UnityEngine;
using LiveAppCore.Editor.Domain;

namespace LiveAppCore.Editor.Infrastructure
{
    /// <summary>
    /// iOS 전용 ROM Build Config
    /// </summary>
    /// <remarks>공용 값(회사명/앱명/BundleId/버전/빌드넘버)은 CommonRomBuildConfig 참조</remarks>
    [CreateAssetMenu(fileName = "iOSRomBuildConfig", menuName = "LiveAppCore/Build/iOSRomBuildConfig")]
    public class iosRomBuildConfig : ScriptableObject, IiOSRomBuildConfig
    {
        private const string _appleDeveloperTeamId = "H95DZH5HFJ";
        public string TeamID => _appleDeveloperTeamId;

        private const string _targetOSVersion = "15.0";
        public string TargetOSVersion => _targetOSVersion;
    }
}
