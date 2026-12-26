using Cysharp.Threading.Tasks;
using LiveAppCore.Editor.Application;
using LiveAppCore.Editor.Domain;
using LiveAppCore.Editor.Infrastructure;
using StudioSystemSDK.Infrastructure;
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LiveAppCore.Editor.View
{
    public static class RomBuildView
    {
        private const string ConfigDirectory = "Assets/LiveAppCoreAsset/Editor/RomBuild/Infrastructure";
        private const string CommonConfigPath = ConfigDirectory + "/CommonRomBuildConfig.asset";
        private const string iOSConfigPath = ConfigDirectory + "/iOSRomBuildConfig.asset";

        /// <summary>
        /// Rom Build 실행.
        /// </summary>
        /// <param name="platform"></param>
        /// <returns></returns>
        public static async UniTask<bool> ExecuteRomBuild(string platform)
        {
            try
            {
                var isSuccessParse = Enum.TryParse<BuildTarget>(platform, out var target);
                if (!isSuccessParse || Enum.IsDefined(typeof(BuildTarget), target) == false)
                {
                    throw new Exception($"Invalid Platform :: {target}");
                }

                var targetGroup = default(BuildTargetGroup);
                IRomBuildDomain domain = null;
                switch (target)
                {
                    case BuildTarget.StandaloneWindows64:
                        {
                            targetGroup = BuildTargetGroup.Standalone;
                            var commonConfig = LoadConfig<CommonRomBuildConfig>(CommonConfigPath);
                            domain = new WindowsRomBuilder(commonConfig);
                            break;
                        }
                    case BuildTarget.StandaloneWindows:
                        throw new Exception($"Not Supported Platform (32bit) :: {target}");

                    case BuildTarget.Android:
                        throw new Exception($"Not Supported Platform :: {target}");

                    case BuildTarget.iOS:
                        {
                            targetGroup = BuildTargetGroup.iOS;
                            var commonConfig = LoadConfig<CommonRomBuildConfig>(CommonConfigPath);
                            var iOSConfig = LoadConfig<iosRomBuildConfig>(iOSConfigPath);
                            domain = new iOSRomBuilder(commonConfig, iOSConfig);
                            break;
                        }
                    default:
                        throw new Exception($"Invalid Platform :: {target}");
                }

                var application = new RomBuildContext(domain);
                var result = await application.ExecuteRomBuild(targetGroup);
                if (result == false)
                {
                    throw new Exception("ROM Build Failed");
                }
                Debug.Log("ROM Build Success");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.Message);
                return false;
            }
        }

        private static T LoadConfig<T>(string path) where T : ScriptableObject
        {
            var config = AssetDatabase.LoadAssetAtPath<T>(path);
            if (config == null)
            {
                throw new FileNotFoundException($"{typeof(T).Name} not found: {path}");
            }
            return config;
        }

        /// <summary>
        /// OBS Agent 단독 Rom Build 실행. (Windows x64, non-STANDALONE)
        /// </summary>
        public static async UniTask<bool> ExecuteObsAgentRomBuild()
        {
            try
            {
                var commonConfig = LoadConfig<CommonRomBuildConfig>(CommonConfigPath);
                IRomBuildDomain domain = new ObsAgentRomBuilder(commonConfig);

                var application = new RomBuildContext(domain);
                var result = await application.ExecuteRomBuild(BuildTargetGroup.Standalone);
                if (result == false)
                {
                    throw new Exception("OBS Agent ROM Build Failed");
                }
                Debug.Log("OBS Agent ROM Build Success");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.Message);
                return false;
            }
        }
    }
}
