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
    /// Windows(x64) ROM Build 스크립트
    /// </summary>
    /// <remarks>
    /// - LIVEAPP_STANDALONE 심볼을 PlayerSettings(Standalone)에 적용한 상태로 빌드.
    /// - IL2CPP 빌드는 Windows Editor + Visual Studio(C++ 데스크톱 개발 워크로드) 환경에서만 가능.
    /// - 산출물은 exe + _Data 폴더 + UnityPlayer.dll 구성의 폴더. (MSI/설치형은 별도 패키징 필요)
    /// </remarks>
    public class WindowsRomBuilder : IRomBuildDomain
    {
        private IRomBuildConfig _romConfig;

        private const BuildTarget Target = BuildTarget.StandaloneWindows64;
        private const BuildTargetGroup TargetGroup = BuildTargetGroup.Standalone;
        private static readonly NamedBuildTarget NamedTarget = NamedBuildTarget.Standalone;

        // const로 두면 분기문에서 CS0162(도달 불가 코드) 경고가 나므로 static readonly 사용
        private static readonly ScriptingImplementation ScriptingBackend = ScriptingImplementation.IL2CPP;

        // TODO EditorEnvironmentSettingView와 심볼 상수를 한 곳으로 통합할 것
        private const string EnvironmentSymbol = "LIVEAPP_STANDALONE";

        private const string BuildRootDirectory = "Builds/Windows";

        private const string ExecutableName = "PersonalLiveApp";
        private const string AppIconPath = "Assets/Icons/AppIcon/AppIcon-1024.png";
        private const string BuildInfoFileName = "build_info.json";

        // 배포하면 안 되는 디버그 폴더 (IL2CPP 생성 소스 / Burst 디버그 정보)
        private const string Il2CppBackupFolderSuffix = "_BackUp_DoNotDistribute";
        private const string BurstDebugFolderSuffix = "_BurstDebugInformation_DoNotDistribute";

        private static readonly string[] RequiredScenePaths =
        {
            "Assets/LiveAppCoreAsset/Core/Scenes/LiveAppCore.unity",
            "Assets/LiveAppCoreAsset/Core/Scenes/LiveAppUI.unity"
        };

        private string _projectDirectoryName;
        private string _buildNumber;

        // 빌드 전 Define Symbol 상태 (Reset 시 원복용)
        private string[] _originalDefineSymbols;

        private string OutputDirectory => Path.Combine(BuildRootDirectory, _projectDirectoryName);
        private string ExecutablePath => Path.Combine(OutputDirectory, $"{ExecutableName}.exe");
        private string DataDirectoryPath => Path.Combine(OutputDirectory, $"{ExecutableName}_Data");
        private string SymbolsDirectory => Path.Combine(BuildRootDirectory, $"{_projectDirectoryName}_Symbols");

        private bool _isResult = false;

        /// <summary>
        /// 생성자
        /// </summary>
        /// <param name="romConfig">공용 Config (회사명/앱명/BundleId/버전/빌드넘버)</param>
        public WindowsRomBuilder(IRomBuildConfig romConfig)
        {
            _romConfig = romConfig ?? throw new ArgumentNullException(nameof(romConfig));

            _buildNumber = DateTime.Now.ToString("yyyyMMddHHmmss");
            _projectDirectoryName = $"PLA_{_buildNumber}";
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

                // 스크립트 중간에 플랫폼을 전환하면 도메인 리로드로 빌드 흐름이 끊길 수 있으므로 전환은 수동으로.
                if (EditorUserBuildSettings.activeBuildTarget != Target)
                {
                    Debug.LogError($"Invalid activeBuildTarget. Expected: {Target}, Actual: {EditorUserBuildSettings.activeBuildTarget}. Build Settings에서 Windows x64로 전환 후 다시 실행하세요.");
                    return false;
                }

                ValidateBuildEnvironment();

                PlayerSettings.companyName = _romConfig.CompanyName;
                PlayerSettings.productName = _romConfig.ProductName;
                PlayerSettings.SetApplicationIdentifier(NamedTarget, _romConfig.BundleIdentifier);
                PlayerSettings.bundleVersion = _romConfig.AppVersion;

                ApplyScriptingBackend();

                // 라이브 송출 앱이므로 포커스를 잃어도 계속 동작해야 함
                PlayerSettings.runInBackground = true;

                ApplyEnvironmentSymbol();

                SetAppIconsIfExists(AppIconPath);

                EnsureRequiredScenes();

                if (Directory.Exists(BuildRootDirectory) == false)
                {
                    Directory.CreateDirectory(BuildRootDirectory);
                }
                if (Directory.Exists(OutputDirectory))
                {
                    Debug.Log($"[WindowsRomBuilder] Delete old build: {OutputDirectory}");
                    Directory.Delete(OutputDirectory, recursive: true);
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("[WindowsRomBuilder] PreProcess completed.");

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
                var enabledScenes = EditorBuildSettings.scenes
                    .Where(scene => scene.enabled)
                    .Select(scene => scene.path)
                    .ToArray();

                if (enabledScenes.Length <= 0)
                {
                    throw new InvalidOperationException("No enabled scenes found in Build Settings.");
                }

                var options = new BuildPlayerOptions
                {
                    scenes = enabledScenes,
                    locationPathName = ExecutablePath,
                    target = Target,
                    targetGroup = TargetGroup,
                    options = BuildOptions.None,
                    // PlayerSettings 적용과 별개로, Player 컴파일 시점에도 심볼이 확실히 포함되도록 이중 보장
                    extraScriptingDefines = new[] { EnvironmentSymbol }
                };

                Debug.Log($"[WindowsRomBuilder] Build started. Path: {ExecutablePath}, Backend: {ScriptingBackend}, Symbol: {EnvironmentSymbol}");

                var report = UnityEditor.BuildPipeline.BuildPlayer(options);
                var summary = report.summary;

                Debug.Log($"[WindowsRomBuilder] Build finished. Result: {summary.result}, TotalSize: {summary.totalSize}, TotalTime: {summary.totalTime}");

                if (summary.result != BuildResult.Succeeded)
                {
                    LogBuildErrors(report);
                    throw new Exception($"Windows build failed. Result: {summary.result}");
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

                MoveToDoNotDistributePath();

                WriteBuildInfo();

                Debug.Log($"[WindowsRomBuilder] PostProcess completed. Output: {OutputDirectory}");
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

        private static void ValidateBuildEnvironment()
        {
            if (UnityEditor.BuildPipeline.IsBuildTargetSupported(TargetGroup, Target) == false)
            {
                throw new InvalidOperationException("Windows Build Support 모듈이 설치되어 있지 않습니다. Unity Hub에서 모듈을 추가하세요.");
            }

            if (ScriptingBackend == ScriptingImplementation.IL2CPP &&
                UnityEngine.Application.platform != RuntimePlatform.WindowsEditor)
            {
                throw new InvalidOperationException("Windows IL2CPP 빌드는 Windows Editor에서만 가능합니다. Windows에서 빌드하거나 Scripting Backend를 Mono로 변경하세요.");
            }
        }

        private static void ApplyScriptingBackend()
        {
            PlayerSettings.SetScriptingBackend(NamedTarget, ScriptingBackend);

            if (ScriptingBackend == ScriptingImplementation.IL2CPP)
            {
                PlayerSettings.SetIl2CppCompilerConfiguration(NamedTarget, Il2CppCompilerConfiguration.Release);
            }

            Debug.Log($"[WindowsRomBuilder] Scripting backend applied: {ScriptingBackend}");
        }

        private void ApplyEnvironmentSymbol()
        {
            PlayerSettings.GetScriptingDefineSymbols(NamedTarget, out string[] defines);
            _originalDefineSymbols = defines;

            if (defines.Contains(EnvironmentSymbol) == false)
            {
                var appliedDefines = defines.Append(EnvironmentSymbol).ToArray();
                PlayerSettings.SetScriptingDefineSymbols(NamedTarget, appliedDefines);
            }

            // 실제 적용 여부 검증
            PlayerSettings.GetScriptingDefineSymbols(NamedTarget, out string[] appliedResult);
            if (appliedResult.Contains(EnvironmentSymbol) == false)
            {
                throw new InvalidOperationException($"Failed to apply scripting define symbol: {EnvironmentSymbol}");
            }

            Debug.Log($"[WindowsRomBuilder] Define symbols ({NamedTarget.TargetName}): {string.Join(";", appliedResult)}");
        }

        private void RestoreEnvironmentSymbol()
        {
            if (_originalDefineSymbols == null)
            {
                return;
            }

            PlayerSettings.SetScriptingDefineSymbols(NamedTarget, _originalDefineSymbols);
            Debug.Log($"[WindowsRomBuilder] Define symbols restored: {string.Join(";", _originalDefineSymbols)}");
            _originalDefineSymbols = null;
        }

        private static void SetAppIconsIfExists(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("App icon path is empty.", nameof(path));
            }

            // 최신 파일 상태를 Unity AssetDatabase에 반영
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            Texture2D sourceIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);

            if (sourceIcon == null)
            {
                throw new FileNotFoundException($"Failed to load app icon: {path}", path);
            }

            if (sourceIcon.width != 1024 ||
                sourceIcon.height != 1024)
            {
                throw new InvalidOperationException($"App icon must be 1024x1024. Current={sourceIcon.width}x{sourceIcon.height}, Path={path}");
            }

            int[] iconSizes = PlayerSettings.GetIconSizes(NamedTarget, IconKind.Application);

            if (iconSizes == null ||
                iconSizes.Length == 0)
            {
                throw new InvalidOperationException("No Standalone application icon slots were found.");
            }

            Texture2D[] icons = Enumerable.Repeat(sourceIcon, iconSizes.Length).ToArray();
            PlayerSettings.SetIcons(NamedTarget, icons, IconKind.Application);

            AssetDatabase.SaveAssets();

            // 실제 적용 여부 검증
            Texture2D[] appliedIcons = PlayerSettings.GetIcons(NamedTarget, IconKind.Application);

            if (appliedIcons == null ||
                appliedIcons.Length != iconSizes.Length ||
                appliedIcons.Any(icon => icon == null))
            {
                throw new InvalidOperationException("One or more Standalone app icon slots are empty.");
            }

            Debug.Log($"[WindowsRomBuilder] Windows app icon configured. Source={path}, Sizes={string.Join(",", iconSizes)}");
        }

        // TODO iOSRomBuilder와 동일 로직. 공용 유틸로 분리 검토 @Choi 26.12.16
        private static void EnsureRequiredScenes()
        {
            var currentScenes = EditorBuildSettings.scenes.ToList();
            var paths = currentScenes.Select(scene => scene.path);
            var knownScenePaths = new HashSet<string>(paths);

            bool changed = false;

            foreach (string scenePath in RequiredScenePaths)
            {
                if (File.Exists(scenePath) == false)
                {
                    throw new FileNotFoundException($"Required scene not found: {scenePath}");
                }

                if (knownScenePaths.Contains(scenePath))
                {
                    var index = currentScenes.FindIndex(scene => scene.path == scenePath);
                    if (index >= 0 && currentScenes[index].enabled == false)
                    {
                        currentScenes[index] = new EditorBuildSettingsScene(scenePath, true);
                        changed = true;
                        Debug.Log($"[WindowsRomBuilder] Enabled scene: {scenePath}");
                    }
                    continue;
                }

                currentScenes.Add(new EditorBuildSettingsScene(scenePath, true));
                changed = true;

                Debug.Log($"[WindowsRomBuilder] Added scene to Build Settings: {scenePath}");
            }

            if (changed)
            {
                EditorBuildSettings.scenes = currentScenes.ToArray();
            }
        }

        private static void LogBuildErrors(BuildReport report)
        {
            foreach (var step in report.steps)
            {
                foreach (var message in step.messages)
                {
                    if (message.type == LogType.Error || message.type == LogType.Exception)
                    {
                        Debug.LogError($"[WindowsRomBuilder] [{step.name}] {message.content}");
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

            if (ScriptingBackend == ScriptingImplementation.IL2CPP)
            {
                string gameAssemblyPath = Path.Combine(OutputDirectory, "GameAssembly.dll");
                if (File.Exists(gameAssemblyPath) == false)
                {
                    throw new FileNotFoundException($"GameAssembly.dll not found. IL2CPP 빌드가 정상적으로 수행되지 않았습니다: {gameAssemblyPath}");
                }
            }

            Debug.Log("[WindowsRomBuilder] Build output validated.");
        }

        /// <summary>
        /// 배포 금지 폴더를 산출물 폴더 밖(_Symbols)으로 이동. 
        /// (크래시 분석용으로 보관)
        /// </summary>
        private void MoveToDoNotDistributePath()
        {
            string[] doNotShipFolders =
            {
                Path.Combine( OutputDirectory, $"{ExecutableName}{Il2CppBackupFolderSuffix}" ),
                Path.Combine( OutputDirectory, $"{ExecutableName}{BurstDebugFolderSuffix}" )
            };

            foreach (string folder in doNotShipFolders)
            {
                if (Directory.Exists(folder) == false)
                {
                    continue;
                }

                if (Directory.Exists(SymbolsDirectory) == false)
                {
                    Directory.CreateDirectory(SymbolsDirectory);
                }

                string destination = Path.Combine(SymbolsDirectory, Path.GetFileName(folder));
                Directory.Move(folder, destination);

                Debug.Log($"[WindowsRomBuilder] Moved do-not-ship folder: {folder} -> {destination}");
            }
        }

        private void WriteBuildInfo()
        {
            var buildInfo = new BuildInfo
            {
                companyName = _romConfig.CompanyName,
                productName = _romConfig.ProductName,
                appVersion = _romConfig.AppVersion,
                buildNumber = _romConfig.BuildNumber,
                buildTimestamp = _buildNumber,
                buildTarget = Target.ToString(),
                scriptingBackend = ScriptingBackend.ToString(),
                environmentSymbol = EnvironmentSymbol,
                unityVersion = UnityEngine.Application.unityVersion,
                builtAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };

            string path = Path.Combine(OutputDirectory, BuildInfoFileName);
            File.WriteAllText(path, JsonUtility.ToJson(buildInfo, prettyPrint: true));

            Debug.Log($"[WindowsRomBuilder] Build info written: {path}");
        }

        private void ResetBuildSettings()
        {
            // 수동 빌드가 안 되도록 빌드 설정을 초기화.
            PlayerSettings.companyName = string.Empty;
            PlayerSettings.productName = string.Empty;
            PlayerSettings.SetApplicationIdentifier(NamedTarget, string.Empty);
            PlayerSettings.bundleVersion = string.Empty;
            Texture2D[] emptyIcons = new Texture2D[0];
            PlayerSettings.SetIcons(NamedTarget, emptyIcons, IconKind.Application);

            // 빌드 전 Define Symbol 상태로 원복 (에디터 메뉴 토글 상태 유지)
            RestoreEnvironmentSymbol();

            Debug.Log("[WindowsRomBuilder] Reset Complete");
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