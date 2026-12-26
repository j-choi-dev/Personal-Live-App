#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN

using System;
using System.IO;
using UnityEngine;

namespace ObsAgentLaunchAgent
{
    [Serializable]
    public sealed class ObsAgentLaunchConfiguration
    {
        [Header("Agent HTTP Server")]
        public int listenPort = 7443;
        public bool allowLanClients = true;
        public bool autoStartServer = true;
        public string agentToken = string.Empty;

        [Header("OBS Process")]
        public string obsExecutablePath =
            @"C:\Program Files\obs-studio\bin\64bit\obs64.exe";

        public string profileName = string.Empty;
        public string sceneCollectionName = string.Empty;
        public string defaultSceneName = string.Empty;
        public bool minimizeToTray = true;

        [Header("OBS WebSocket")]
        public int obsWebSocketPort = 4455;
        public string obsWebSocketPassword = string.Empty;

        [Header("After New OBS Launch")]
        public bool setSceneAfterLaunch = true;
        public bool startRecordingAfterLaunch;
        public bool startStreamingAfterLaunch;

        public ObsAgentLaunchConfiguration Clone()
        {
            return new ObsAgentLaunchConfiguration
            {
                listenPort = listenPort,
                allowLanClients = allowLanClients,
                autoStartServer = autoStartServer,
                agentToken = agentToken,

                obsExecutablePath = obsExecutablePath,
                profileName = profileName,
                sceneCollectionName = sceneCollectionName,
                defaultSceneName = defaultSceneName,
                minimizeToTray = minimizeToTray,

                obsWebSocketPort = obsWebSocketPort,
                obsWebSocketPassword = obsWebSocketPassword,

                setSceneAfterLaunch = setSceneAfterLaunch,
                startRecordingAfterLaunch = startRecordingAfterLaunch,
                startStreamingAfterLaunch = startStreamingAfterLaunch
            };
        }
    }

    [Serializable]
    public sealed class AgentLaunchApiResponse
    {
        public bool success;
        public string message;
        public bool obsRunning;
        public bool launched;
        public string utcTime;

        public static AgentLaunchApiResponse Ok(
            string message,
            bool obsRunning,
            bool launched = false )
        {
            return new AgentLaunchApiResponse
            {
                success = true,
                message = message,
                obsRunning = obsRunning,
                launched = launched,
                utcTime = DateTime.UtcNow.ToString( "O" )
            };
        }

        public static AgentLaunchApiResponse Error(
            string message,
            bool obsRunning )
        {
            return new AgentLaunchApiResponse
            {
                success = false,
                message = message,
                obsRunning = obsRunning,
                launched = false,
                utcTime = DateTime.UtcNow.ToString( "O" )
            };
        }
    }

    [Serializable]
    public sealed class SceneCommandRequest
    {
        public string sceneName;
    }

    [Serializable]
    internal sealed class ObsSceneRequestData
    {
        public string sceneName;
    }

    public static class ObsAgentConfigStore
    {
        private const string FileName = "obs-agent-config.json";

        public static string ConfigPath =>
            Path.Combine( Application.persistentDataPath, FileName );

        public static ObsAgentLaunchConfiguration Load()
        {
            try
            {
                if( !File.Exists( ConfigPath ) )
                {
                    return new ObsAgentLaunchConfiguration();
                }

                string json = File.ReadAllText(ConfigPath);
                ObsAgentLaunchConfiguration config =
                    JsonUtility.FromJson<ObsAgentLaunchConfiguration>(json);

                return config ?? new ObsAgentLaunchConfiguration();
            }
            catch( Exception exception )
            {
                Debug.LogException( exception );
                return new ObsAgentLaunchConfiguration();
            }
        }

        public static void Save(ObsAgentLaunchConfiguration config )
        {
            if( config == null )
            {
                throw new ArgumentNullException( nameof( config ) );
            }

            string directory = Path.GetDirectoryName(ConfigPath);

            if( !string.IsNullOrWhiteSpace( directory ) )
            {
                Directory.CreateDirectory( directory );
            }

            string json = JsonUtility.ToJson(config, true);
            File.WriteAllText( ConfigPath, json );
        }
    }
}

#endif