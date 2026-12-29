using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
#if UNITY_ANDROID
using UnityEditor.Android;
#endif

namespace LiveAppCore.Editor.Infrastructure
{
    /// <summary>
    /// 모바일(iOS / Android) 빌드 결과물에서 PC 전용 StreamingAssets 를 제거
    /// </summary>
    public sealed class MobileStreamingAssetsProcessor : IPreprocessBuildWithReport, IPostprocessBuildWithReport
#if UNITY_ANDROID
        , IPostGenerateGradleAndroidProject
#endif
    {
        /// <summary>
        /// 모바일 빌드에서 제거할 파일 (StreamingAssets 기준 상대 경로)
        /// </summary>
        private static readonly string[] PcOnlyStreamingAssets =
        {
            "Config/youtubeAuth.bin"
        };

        private const string LogPrefix = "[MobileStreamingAssetsStripper]";

        // 다른 빌드 후처리(Xcode 프로젝트 수정 등)보다 먼저 실행
        public int callbackOrder => 0;

        /// <summary>
        /// Android 를 Active Build Target 이 아닌 상태에서 빌드하면 Gradle 후처리가 컴파일되지 않으므로 빌드를 막는다
        /// </summary>
        public void OnPreprocessBuild(BuildReport report)
        {
#if !UNITY_ANDROID
            if (report.summary.platform == BuildTarget.Android)
            {
                throw new BuildFailedException($"{LogPrefix} Android 빌드는 Build Settings 에서 Android 로 전환한 뒤 실행하세요. (PC 전용 파일 제거 처리가 동작하지 않습니다)");
            }
#endif
        }

        /// <summary>
        /// iOS : Xcode 프로젝트의 Data/Raw (= StreamingAssets) 에서 삭제
        /// </summary>
        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
            {
                return;
            }

            string rawDirectory = Path.Combine(report.summary.outputPath, "Data", "Raw");
            if (Directory.Exists(rawDirectory) == false)
            {
                throw new BuildFailedException($"{LogPrefix} iOS StreamingAssets 폴더를 찾지 못했습니다: {rawDirectory}");
            }

            RemoveFiles(new[] { rawDirectory });
        }

#if UNITY_ANDROID
        /// <summary>
        /// Android : Gradle 프로젝트 생성 직후(APK/AAB 조립 전)에 assets 에서 삭제
        /// </summary>
        /// <param name="path">unityLibrary 모듈 경로</param>
        public void OnPostGenerateGradleAndroidProject( string path )
        {
            // StreamingAssets 는 unityLibrary/src/main/assets 에 들어가지만,
            // Play Asset Delivery 사용 시 별도 Asset Pack 모듈로 나뉠 수 있으므로 Gradle 프로젝트 전체의 assets 폴더를 대상으로 한다.
            string gradleRoot = Directory.GetParent( path )?.FullName ?? path;

            var assetDirectories = Directory
                .GetDirectories( gradleRoot, "assets", SearchOption.AllDirectories )
                .Where( directory => NormalizePath( directory ).Contains( "/src/main/assets" ) )
                .ToArray();

            if( assetDirectories.Length == 0 )
            {
                throw new BuildFailedException( $"{LogPrefix} Android assets 폴더를 찾지 못했습니다: {gradleRoot}" );
            }

            RemoveFiles( assetDirectories );
        }
#endif

        private static void RemoveFiles(IEnumerable<string> streamingAssetsRoots)
        {
            int removedCount = 0;

            foreach (string root in streamingAssetsRoots)
            {
                foreach (string relativePath in PcOnlyStreamingAssets)
                {
                    string fullPath = Path.Combine(root, relativePath);
                    if (File.Exists(fullPath) == false)
                    {
                        continue;
                    }

                    try
                    {
                        File.Delete(fullPath);
                    }
                    catch (Exception exception)
                    {
                        // 삭제하지 못한 채 빌드가 끝나면 인증 파일이 배포되므로 빌드 실패 처리
                        throw new BuildFailedException($"{LogPrefix} 파일 삭제 실패: {fullPath}\n{exception.Message}");
                    }

                    removedCount++;
                    Debug.Log($"{LogPrefix} Removed: {fullPath}");
                }
            }

            if (removedCount == 0)
            {
                Debug.LogWarning($"{LogPrefix} 제거 대상 파일이 빌드 결과물에 없습니다: {string.Join(", ", PcOnlyStreamingAssets)}");
            }
        }

        private static string NormalizePath(string path)
            => path.Replace('\\', '/');
    }
}
