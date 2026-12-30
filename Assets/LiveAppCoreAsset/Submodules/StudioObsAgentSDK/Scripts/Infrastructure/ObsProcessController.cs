#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace StudioObsAgentSDK.Infrastructure
{
    /// <summary>
    /// IObsProcessDomain 구현체. 
    /// (OBS 실행 파일 경로 처리, 프로세스 실행, 실행 여부 확인)
    /// </summary>
    public sealed class ObsProcessController : IObsProcessDomain
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        private const string DefaultObsPath = @"C:\Program Files\obs-studio\bin\64bit\obs64.exe";
#elif UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
        private const string DefaultObsExecutablePathUppercase = "/Applications/OBS.app/Contents/MacOS/OBS";
        private const string DefaultObsExecutablePathLowercase = "/Applications/OBS.app/Contents/MacOS/obs";
#endif

        public bool IsRunning()
        {
            try
            {
                foreach( string processName in GetObsProcessNames() )
                {
                    Process[] processes = Process.GetProcessesByName( processName);
                    bool found = processes.Length > 0;
                    foreach( Process process in processes )
                    {
                        process.Dispose();
                    }

                    if( found )
                    {
                        return true;
                    }
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        public string FindDefaultExecutablePath()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            return DefaultObsPath;
#elif UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            if( File.Exists( DefaultObsExecutablePathUppercase ) )
            {
                return DefaultObsExecutablePathUppercase;
            }
            if( File.Exists( DefaultObsExecutablePathLowercase ) )
            {
                return DefaultObsExecutablePathLowercase;
            }
            // 설치 여부를 아직 확인할 수 없을 때 보여줄 기본값
            return DefaultObsExecutablePathUppercase;
#else
            return string.Empty;
#endif
        }

        public string ResolveExecutablePath( string inputPath )
        {
            if (string.IsNullOrWhiteSpace( inputPath ))
            {
                return string.Empty;
            }

            string path = inputPath.Trim().Trim('"');

#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            if( path.EndsWith( ".app", StringComparison.OrdinalIgnoreCase ) )
            {
                string uppercaseExecutable = Path.Combine( path, "Contents", "MacOS", "OBS" );
                if( File.Exists( uppercaseExecutable ) )
                {
                    return uppercaseExecutable;
                }

                string lowercaseExecutable = Path.Combine( path, "Contents", "MacOS", "obs" );
                if( File.Exists( lowercaseExecutable ) )
                {
                    return lowercaseExecutable;
                }
                return uppercaseExecutable;
            }
#endif
            return path;
        }

        public Task<ObsCommandResult> LaunchAsync( ObsLaunchValue launch, CancellationToken cancellationToken )
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                if( launch == null || string.IsNullOrWhiteSpace( launch.ExecutablePath ) )
                {
                    return Task.FromResult( ObsCommandResult.Fail( "OBS 실행 파일 경로가 비어 있습니다." ) );
                }
                if( File.Exists( launch.ExecutablePath ) == false )
                {
                    return Task.FromResult( ObsCommandResult.Fail( "OBS 실행 파일을 찾을 수 없습니다." ) );
                }

                string workingDirectory = Path.GetDirectoryName( launch.ExecutablePath );
                if( string.IsNullOrWhiteSpace( workingDirectory ) )
                {
                    return Task.FromResult( ObsCommandResult.Fail( "OBS Working Directory를 확인할 수 없습니다." ) );
                }

                var startInfo = new ProcessStartInfo
                {
                    FileName = launch.ExecutablePath,
                    WorkingDirectory = workingDirectory,
                    UseShellExecute = false,
                    Arguments = BuildLaunchArguments( launch )
                };

                Process process = Process.Start( startInfo );
                if( process == null )
                {
                    return Task.FromResult( ObsCommandResult.Fail( "OBS 프로세스를 시작하지 못했습니다." ) );
                }
                process.Dispose();

                return Task.FromResult( ObsCommandResult.Ok( "OBS 프로세스를 새로 실행했습니다." ) );
            }
            catch( OperationCanceledException )
            {
                throw;
            }
            catch( Exception exception )
            {
                return Task.FromResult( ObsCommandResult.Fail( exception.Message ) );
            }
        }

        private static string[] GetObsProcessNames()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            return new[] { "obs64" };
#elif UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            return new[] { "OBS", "obs" };
#else
            return Array.Empty<string>();
#endif
        }

        private static string BuildLaunchArguments( ObsLaunchValue launch )
        {
            var arguments = new List<string>();
            AddNamedArgument( arguments, "--profile", launch.ProfileName );
            AddNamedArgument( arguments, "--collection", launch.SceneCollectionName );
            AddNamedArgument( arguments, "--scene", launch.DefaultSceneName );
            if( launch.MinimizeToTray )
            {
                arguments.Add( "--minimize-to-tray" );
            }
            return string.Join( " ", arguments );
        }

        private static void AddNamedArgument( ICollection<string> arguments, string argumentName, string value )
        {
            if( string.IsNullOrWhiteSpace( value ) )
            {
                return;
            }
            arguments.Add( argumentName );
            arguments.Add( QuoteWindowsArgument( value.Trim() ) );
        }

        private static string QuoteWindowsArgument( string value )
        {
            if( string.IsNullOrEmpty( value ) )
            {
                return "\"\"";
            }
            bool needsQuotes = value.IndexOfAny( new[] { ' ', '\t', '\n', '\v', '"' }) >= 0;
            if( !needsQuotes )
            {
                return value;
            }

            var builder = new StringBuilder();
            builder.Append( '"' );

            int backslashCount = 0;

            foreach( char character in value )
            {
                if( character == '\\' )
                {
                    backslashCount++;
                    continue;
                }

                if( character == '"' )
                {
                    builder.Append( '\\', backslashCount * 2 + 1 );
                    builder.Append( '"' );
                    backslashCount = 0;
                    continue;
                }

                builder.Append( '\\', backslashCount );
                backslashCount = 0;
                builder.Append( character );
            }

            builder.Append( '\\', backslashCount * 2 );
            builder.Append( '"' );

            return builder.ToString();
        }
    }
}
#endif
