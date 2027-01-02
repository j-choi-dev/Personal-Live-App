#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using System;
using System.IO;
using UnityEngine;

namespace StudioObsAgentSDK.Infrastructure
{
    /// <summary>
    /// IObsAgentConfigDomain 구현. 
    /// (현재 설정을 메모리에 보관하고 persistentDataPath/obs-agent-config.json 에 저장)
    /// </summary>
    public sealed class ObsAgentConfigInfrastructure : IObsAgentConfigDomain
    {
        private readonly object _configLock = new object();
        private readonly string _configPath;

        private ObsAgentConfiguration _current = new ObsAgentConfiguration();

        public ObsAgentConfiguration Current
        {
            get
            {
                lock( _configLock )
                {
                    return _current.Clone();
                }
            }
        }

        public ObsAgentConfigInfrastructure()
        {
            // persistentDataPath 는 메인 스레드에서만 읽을 수 있으므로 생성 시점에 경로를 확정
            _configPath = Path.Combine( UnityEngine.Application.persistentDataPath, ObsAgentConstValue.ConfigFileName );
        }

        public ObsAgentConfiguration Load()
        {
            ObsAgentConfiguration loaded = ReadFile();
            lock( _configLock )
            {
                _current = loaded;
                return _current.Clone();
            }
        }

        public bool Save( ObsAgentConfiguration config )
        {
            if( config == null )
            {
                return false;
            }

            ObsAgentConfiguration snapshot = config.Clone();
            lock( _configLock )
            {
                _current = snapshot;
            }

            try
            {
                string directory = Path.GetDirectoryName( _configPath );
                if( string.IsNullOrWhiteSpace( directory ) == false )
                {
                    Directory.CreateDirectory( directory );
                }

                string json = JsonUtility.ToJson( snapshot, true );
                File.WriteAllText( _configPath, json );
                return true;
            }
            catch( Exception exception )
            {
                Debug.LogException( exception );
                return false;
            }
        }

        private ObsAgentConfiguration ReadFile()
        {
            try
            {
                if( File.Exists( _configPath ) == false )
                {
                    return new ObsAgentConfiguration();
                }

                string json = File.ReadAllText( _configPath );
                ObsAgentConfiguration config = JsonUtility.FromJson<ObsAgentConfiguration>( json );
                return config ?? new ObsAgentConfiguration();
            }
            catch( Exception exception )
            {
                Debug.LogException( exception );
                return new ObsAgentConfiguration();
            }
        }
    }
}
#endif
