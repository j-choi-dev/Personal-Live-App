using UnityEngine;
using LiveAppCore.Editor.Domain;

namespace LiveAppCore.Editor.Infrastructure
{
    /// <summary>
    /// 플랫폼 공용 ROM Build Config (iOS / Windows 공통)
    /// </summary>
    [CreateAssetMenu(fileName = "CommonRomBuildConfig", menuName = "LiveAppCore/Build/CommonRomBuildConfig")]
    public class CommonRomBuildConfig : ScriptableObject, IRomBuildConfig
    {
        private const string _bundleIdentifier = "com.weavr-corp.liveapp";
        public string BundleIdentifier => _bundleIdentifier;

        private const string _companyName = "WeaVR";
        public string CompanyName => _companyName;

        private const string _productName = "Personal Live App";
        public string ProductName => _productName;

        [SerializeField] private string _appVersion = "0.0.1";
        public string AppVersion => _appVersion;

        [SerializeField] private int _buildNumber = 1;
        public int BuildNumber => _buildNumber;
    }
}