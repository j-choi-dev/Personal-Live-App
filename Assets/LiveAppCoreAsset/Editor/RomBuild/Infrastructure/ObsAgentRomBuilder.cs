using Cysharp.Threading.Tasks;
using LiveAppCore.Editor.Domain;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LiveAppCore.Editor.Infrastructure
{
    /// <summary>
    /// OBS Agent 단독 실행 파일 Windows(x64) ROM Build 스크립트
    /// </summary>
    /// <remarks>
    /// - non-STANDALONE 구성 : LIVEAPP_STANDALONE 심볼을 제거한 상태로 빌드.
    /// - EditorBuildSettings의 씬 목록은 사용/변경하지 않고, OBSAgent 씬만 지정해서 빌드.
    /// - 원본 Agent 프로젝트(obs-pc-agent)와 동일하게 Mono 백엔드로 빌드.
    /// - ProductName을 본 앱과 다르게 지정하여 persistentDataPath(설정 파일 저장 위치)를 분리.
    ///  @Choi
    /// </remarks>
    public class ObsAgentRomBuilder : IRomBuildDomain
    {
        private IRomBuildConfig _romConfig;

        private const BuildTarget Target = BuildTarget.StandaloneWindows64;
        private const BuildTargetGroup TargetGroup = BuildTargetGroup.Standalone;
        private static readonly NamedBuildTarget NamedTarget = NamedBuildTarget.Standalone;

        // const로 두면 분기문에서 CS0162(도달 불가 코드) 경고가 나므로 static readonly 사용 @Choi
        private static readonly ScriptingImplementation ScriptingBackend = ScriptingImplementation.Mono2x;

        // TODO EditorEnvironmentSettingView / WindowsRomBuilder와 심볼 상수를 한 곳으로 통합할 것
        private const string EnvironmentSymbol = "LIVEAPP_STANDALONE";

        // 본 앱(Personal Live App)과 겹치지 않도록 Agent 전용 이름 사용
        private const string ProductName = "Personal Live App OBS Agent";
        private const string BundleIdentifierSuffix = ".obsagent";
        private const string ExecutableName = "PersonalLiveAppObsAgent";

        private const string BuildRootDirectory = "Builds/ObsAgent";
        private const string BuildInfoFileName = "build_info.json";

        // Agent 실행에 필요한 StreamingAssets (StreamingAssets 기준 상대 경로).
        // 이외의 파일(본 앱용 auth.bin / awsConfig.bin / ResourceInfo.bin 등)은 빌드 결과물에서 삭제한다.
        private static readonly string[] RequiredStreamingAssets =
        {
            "Config/youtubeAuth.bin"
        };

        private static readonly string[] ScenePaths =
        {
            "Assets/LiveAppCoreAsset/Submodules/StudioObsAgentSDK/Scene/OBSAgent.unity"
        };

        private string _projectDirectoryName;
        private string _buildNumber;

        // 빌드 전 상태 (Reset 시 원복용)
        private string[] _originalDefineSymbols;
        private ScriptingImplementation? _originalScriptingBackend;

        private string OutputDirectory => Path.Combine(BuildRootDirectory, _projectDirectoryName);
        private string ExecutablePath => Path.Combine(OutputDirectory, $"{ExecutableName}.exe");
        private string DataDirectoryPath => Path.Combine(OutputDirectory, $"{ExecutableName}_Data");
        private string StreamingAssetsPath => Path.Combine(DataDirectoryPath, "StreamingAssets");

        private bool _isResult = false;

        /// <summary>
        /// 생성자
        /// </summary>
        /// <param name="romConfig">공용 Config (회사명/BundleId/버전/빌드넘버). ProductName은 Agent 전용 값을 사용</param>
        public ObsAgentRomBuilder(IRomBuildConfig romConfig)
        {
            _romConfig = romConfig ?? throw new ArgumentNullException(nameof(romConfig));

            _buildNumber = DateTime.Now.ToString("yyyyMMddHHmmss");
            _projectDirectoryName = $"PLA_ObsAgent_{_buildNumber}";
        }

        public async UniTask<bool> PreProcess(BuildTargetGroup platform)
        {
            try
            {
                if (platform != TargetGroup)
                {
                    Debug.LogError($"Invalid platform. Expected: {TargetGroup}, Actual: {platform}");
                    return false;
                }

                // 스크립트 중간에 플랫폼을 전환하면 도메인 리로드로 빌드 흐름이 끊길 수 있으므로 전환은 수동으로. @Choi
                if (EditorUserBuildSettings.activeBuildTarget != Target)
                {
                    Debug.LogError($"Invalid activeBuildTarget. Expected: {Target}, Actual: {EditorUserBuildSettings.activeBuildTarget}. Build Settings에서 Windows x64로 전환 후 다시 실행하세요.");
                    return false;
                }

                if (UnityEditor.BuildPipeline.IsBuildTargetSupported(TargetGroup, Target) == false)
                {
                    throw new InvalidOperationException("Windows Build Support 모듈이 설치되어 있지 않습니다. Unity Hub에서 모듈을 추가하세요.");
                }

                ValidateScenes();

                PlayerSettings.companyName = _romConfig.CompanyName;
                PlayerSettings.productName = ProductName;
                PlayerSettings.SetApplicationIdentifier(NamedTarget, $"{_romConfig.BundleIdentifier}{BundleIdentifierSuffix}");
                PlayerSettings.bundleVersion = _romConfig.AppVersion;

                ApplyScriptingBackend();

                // OBS를 조작하는 동안 포커스를 잃어도 Agent 서버가 계속 동작해야 함
                PlayerSettings.runInBackground = true;

                RemoveEnvironmentSymbol();

                if (Directory.Exists(BuildRootDirectory) == false)
                {
                    Directory.CreateDirectory(BuildRootDirectory);
                }
                if (Directory.Exists(OutputDirectory))
                {
                    Debug.Log($"[ObsAgentRomBuilder] Delete old build: {OutputDirectory}");
                    Directory.Delete(OutputDirectory, recursive: true);
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("[ObsAgentRomBuilder] PreProcess completed.");

                _isResult = true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                ResetBuildSettings();
                _isResult = false;
            }
            return _isResult;
        }

        public async UniTask<bool> BuildProcess(BuildTargetGroup platform)
        {
            try
            {
                // EditorBuildSettings.scenes는 본 앱용이므로 사용하지 않고, Agent 씬만 직접 지정
                var options = new BuildPlayerOptions
                {
                    scenes = ScenePaths,
                    locationPathName = ExecutablePath,
                    target = Target,
                    targetGroup = TargetGroup,
                    options = BuildOptions.None
                };

                Debug.Log($"[ObsAgentRomBuilder] Build started. Path: {ExecutablePath}, Backend: {ScriptingBackend}, Scenes: {string.Join(", ", ScenePaths)}");

                var report = UnityEditor.BuildPipeline.BuildPlayer(options);
                var summary = report.summary;

                Debug.Log($"[ObsAgentRomBuilder] Build finished. Result: {summary.result}, TotalSize: {summary.totalSize}, TotalTime: {summary.totalTime}");

                if (summary.result != BuildResult.Succeeded)
                {
                    LogBuildErrors(report);
                    throw new Exception($"OBS Agent build failed. Result: {summary.result}");
                }
                _isResult = true;
                return _isResult;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                ResetBuildSettings();
                _isResult = false;
            }
            return _isResult;
        }

        public async UniTask<bool> PostProcess(BuildTargetGroup platform)
        {
            try
            {
                ValidateBuildOutput();

                StripStreamingAssets();

                WriteBuildInfo();

                Debug.Log($"[ObsAgentRomBuilder] PostProcess completed. Output: {OutputDirectory}");
                _isResult = true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                _isResult = false;
            }
            finally
            {
                ResetBuildSettings();
            }
            return _isResult;
        }

        private static void ValidateScenes()
        {
            foreach (string scenePath in ScenePaths)
            {
                if (File.Exists(scenePath) == false)
                {
                    throw new FileNotFoundException($"OBS Agent scene not found: {scenePath}");
                }
            }
        }

        private void ApplyScriptingBackend()
        {
            _originalScriptingBackend = PlayerSettings.GetScriptingBackend(NamedTarget);
            PlayerSettings.SetScriptingBackend(NamedTarget, ScriptingBackend);

            Debug.Log($"[ObsAgentRomBuilder] Scripting backend applied: {ScriptingBackend} (original: {_originalScriptingBackend})");
        }

        private void RestoreScriptingBackend()
        {
            if (_originalScriptingBackend.HasValue == false)
            {
                return;
            }

            PlayerSettings.SetScriptingBackend(NamedTarget, _originalScriptingBackend.Value);
            Debug.Log($"[ObsAgentRomBuilder] Scripting backend restored: {_originalScriptingBackend.Value}");
            _originalScriptingBackend = null;
        }

        /// <summary>
        /// non-STANDALONE 빌드이므로 LIVEAPP_STANDALONE 심볼을 제거
        /// </summary>
        private void RemoveEnvironmentSymbol()
        {
            PlayerSettings.GetScriptingDefineSymbols(NamedTarget, out string[] defines);
            _originalDefineSymbols = defines;

            if (defines.Contains(EnvironmentSymbol))
            {
                var appliedDefines = defines.Where(symbol => symbol != EnvironmentSymbol).ToArray();
                PlayerSettings.SetScriptingDefineSymbols(NamedTarget, appliedDefines);
            }

            // 실제 적용 여부 검증
            PlayerSettings.GetScriptingDefineSymbols(NamedTarget, out string[] appliedResult);
            if (appliedResult.Contains(EnvironmentSymbol))
            {
                throw new InvalidOperationException($"Failed to remove scripting define symbol: {EnvironmentSymbol}");
            }

            Debug.Log($"[ObsAgentRomBuilder] Define symbols ({NamedTarget.TargetName}): {string.Join(";", appliedResult)}");
        }

        private void RestoreEnvironmentSymbol()
        {
            if (_originalDefineSymbols == null)
            {
                return;
            }

            PlayerSettings.SetScriptingDefineSymbols(NamedTarget, _originalDefineSymbols);
            Debug.Log($"[ObsAgentRomBuilder] Define symbols restored: {string.Join(";", _originalDefineSymbols)}");
            _originalDefineSymbols = null;
        }

        private static void LogBuildErrors(BuildReport report)
        {
            foreach (var step in report.steps)
            {
                foreach (var message in step.messages)
                {
                    if (message.type == LogType.Error || message.type == LogType.Exception)
                    {
                        Debug.LogError($"[ObsAgentRomBuilder] [{step.name}] {message.content}");
                    }
                }
            }
        }

        private void ValidateBuildOutput()
        {
            if (File.Exists(ExecutablePath) == false)
            {
                throw new FileNotFoundException($"Executable not found: {ExecutablePath}");
            }

            if (Directory.Exists(DataDirectoryPath) == false)
            {
                throw new DirectoryNotFoundException($"Data directory not found: {DataDirectoryPath}");
            }

            string unityPlayerPath = Path.Combine(OutputDirectory, "UnityPlayer.dll");
            if (File.Exists(unityPlayerPath) == false)
            {
                throw new FileNotFoundException($"UnityPlayer.dll not found: {unityPlayerPath}");
            }

            Debug.Log("[ObsAgentRomBuilder] Build output validated.");
        }

        /// <summary>
        /// Agent에 필요 없는 StreamingAssets 파일을 빌드 결과물에서 삭제
        /// </summary>
        private void StripStreamingAssets()
        {
            if (Directory.Exists(StreamingAssetsPath) == false)
            {
                throw new DirectoryNotFoundException($"StreamingAssets not found: {StreamingAssetsPath}");
            }

            var required = new HashSet<string>(
                RequiredStreamingAssets.Select(NormalizeRelativePath),
                StringComparer.OrdinalIgnoreCase);

            // 필요한 파일이 빠져 있으면 Agent가 YouTube 기능을 쓸 수 없으므로 실패 처리
            foreach (string relativePath in required)
            {
                string fullPath = Path.Combine(StreamingAssetsPath, relativePath);
                if (File.Exists(fullPath) == false)
                {
                    throw new FileNotFoundException($"Required StreamingAssets file not found: {fullPath}");
                }
            }

            int deletedCount = 0;
            foreach (string filePath in Directory.GetFiles(StreamingAssetsPath, "*", SearchOption.AllDirectories))
            {
                string relativePath = NormalizeRelativePath(Path.GetRelativePath(StreamingAssetsPath, filePath));
                if (required.Contains(relativePath))
                {
                    continue;
                }

                File.Delete(filePath);
                deletedCount++;
                Debug.Log($"[ObsAgentRomBuilder] StreamingAssets removed: {relativePath}");
            }

            // 비어 있는 폴더 정리 (깊은 경로부터)
            foreach (string directoryPath in Directory.GetDirectories(StreamingAssetsPath, "*", SearchOption.AllDirectories)
                         .OrderByDescending(path => path.Length))
            {
                if (Directory.EnumerateFileSystemEntries(directoryPath).Any() == false)
                {
                    Directory.Delete(directoryPath);
                }
            }

            Debug.Log($"[ObsAgentRomBuilder] StreamingAssets stripped. Removed: {deletedCount}, Kept: {string.Join(", ", required)}");
        }

        private static string NormalizeRelativePath(string path)
            => path.Replace('\\', '/').TrimStart('/');

        private void WriteBuildInfo()
        {
            var buildInfo = new BuildInfo
            {
                companyName = _romConfig.CompanyName,
                productName = ProductName,
                appVersion = _romConfig.AppVersion,
                buildNumber = _romConfig.BuildNumber,
                buildTimestamp = _buildNumber,
                buildTarget = Target.ToString(),
                scriptingBackend = ScriptingBackend.ToString(),
                environmentSymbol = "(none)",
                unityVersion = UnityEngine.Application.unityVersion,
                builtAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };

            string path = Path.Combine(OutputDirectory, BuildInfoFileName);
            File.WriteAllText(path, JsonUtility.ToJson(buildInfo, prettyPrint: true));

            Debug.Log($"[ObsAgentRomBuilder] Build info written: {path}");
        }

        private void ResetBuildSettings()
        {
            // 수동 빌드가 안 되도록 빌드 설정을 초기화. (WindowsRomBuilder와 동일 정책)
            PlayerSettings.companyName = string.Empty;
            PlayerSettings.productName = string.Empty;
            PlayerSettings.SetApplicationIdentifier(NamedTarget, string.Empty);
            PlayerSettings.bundleVersion = string.Empty;

            RestoreScriptingBackend();

            // 빌드 전 Define Symbol 상태로 원복 (에디터 메뉴 토글 상태 유지)
            RestoreEnvironmentSymbol();

            Debug.Log("[ObsAgentRomBuilder] Reset Complete");
        }

        [Serializable]
        private class BuildInfo
        {
            public string companyName;
            public string productName;
            public string appVersion;
            public int buildNumber;
            public string buildTimestamp;
            public string buildTarget;
            public string scriptingBackend;
            public string environmentSymbol;
            public string unityVersion;
            public string builtAt;
        }
    }
}
