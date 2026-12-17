using LiveAppCore;
using StudioResourceSDK.Domain;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace StudioResourceSDK.Infrastructure
{
    /// <summary>
    /// Inspector 채널 설정 에셋.
    /// </summary>
    /// <remarks>
    /// 타입별 조절 가능 항목, 범위, 위치 계수에 대한 SO
    /// </remarks>
    [CreateAssetMenu(fileName ="TransformChannelSettings", menuName = "LiveAppUI/Transform Channel Settings")]
    public class TransformChannelSettings : ScriptableObject, ITransformChannelSettings
    {
        [Serializable]
        private class ChannelEntry
        {
            public TransformProperty Property;
            public TransformAxis Axis;
            public float Min;
            public float Max;
            //@OH 지원하지 않는 채널 on/off등 설정 추가 시 여기서 26.12.17
        }
        [Serializable]
        private class TypeEntry
        {
            public ResourceType Type;
            [Tooltip("표시 단위 -> 로컬 단위 변환 계수")]
            public float PositionScale = 0.01f;
            public List<ChannelEntry> Channels = new List<ChannelEntry>();
        }
        [SerializeField] private List<TypeEntry> _types = new List<TypeEntry>();

        /// <summary>변환 결과 캐시</summary>
        /// <remarks>
        /// 드래그마다 GetChannels가 호출되므로 매번 리스트를 만들지 않도록 함
        /// </remarks>
        private Dictionary<ResourceType, IReadOnlyList<TransformChannelInfo>> _cache;
        private IReadOnlyList<TransformChannelInfo> EmptyChannels = Array.Empty<TransformChannelInfo>();


        public IReadOnlyList<TransformChannelInfo> GetChannels(ResourceType type)
        {
            if (_cache == null)
            {
                BuildCache();
            }

            return _cache.TryGetValue(type, out IReadOnlyList<TransformChannelInfo> channels)
                ? channels
                : EmptyChannels;
        }

        public float GetPositionScale(ResourceType type)
        {
            TypeEntry entry = _types.Find(arg => arg.Type == type);

            return entry != null
                ? entry.PositionScale
                : 1.0f;
        }

        private void BuildCache()
        {
            _cache = new Dictionary<ResourceType, IReadOnlyList<TransformChannelInfo>>();

            foreach(TypeEntry typeEntry in _types)
            {
                if(_cache.ContainsKey(typeEntry.Type))
                {
                    continue; 
                }

                var channels = new List<TransformChannelInfo>();

                foreach(ChannelEntry channel in typeEntry.Channels)
                {
                    channels.Add(new TransformChannelInfo(channel.Property, channel.Axis, new ValueRange(channel.Min, channel.Max)));
                }

                _cache.Add(typeEntry.Type, channels);
            }
        }

        /// <summary>
        /// 캐시를 비우고 잘못된 설정 경고 로그
        /// </summary>
        /// <remarks>
        /// inspector 편집 시 호출(에디터 전용)
        /// </remarks>
        private void OnValidate()
        {
            _cache = null;

            var seenTypes = new HashSet<ResourceType>();
            foreach(TypeEntry typeEntry in _types)
            {
                if (seenTypes.Add(typeEntry.Type) == false)
                {
                    Debug.LogWarning($"[TransformChannelSettings] 중복된 타입입니다. {typeEntry.Type}", this);
                }
                if(typeEntry.PositionScale <= 0.0f)
                {
                    Debug.LogWarning($"[TransformChannelSettings] 위치 계수는 0보다 커야 합니다. {typeEntry.Type}", this);
                }

                var seenChannels = new HashSet<(TransformProperty, TransformAxis)>();
                foreach(ChannelEntry channel in typeEntry.Channels)
                {
                    if(seenChannels.Add((channel.Property, channel.Axis)) == false)
                    {
                        Debug.LogWarning($"[TransformChannelSettings] 중복된 채널입니다. {typeEntry.Type} {channel.Property}.{channel.Axis}", this);
                    }
                    if(channel.Min > channel.Max)
                    {
                        Debug.LogWarning($"[TransformChannelSettings] 최소값이 최대값보다 큽니다. {typeEntry.Type} {channel.Property}.{channel.Axis}", this);
                    }
                }//inner
            }//outer
        }//OnValidate

        /// <summary>
        /// 기존 TransformInspectorContext에 코드로 정의되어 있던 값을 초기값으로 사용
        /// </summary>
        /// <remarks>
        /// 에셋 생성 시 or inspector Reset 시 unity가 호출(에디터 전용)
        /// </remarks>
        private void Reset()
        {
            _types = new List<TypeEntry>
            {
                CreateDefaultType(ResourceType.Character, 0.01f),
                CreateDefaultType(ResourceType.Prop, 0.01f),
                CreateDefaultType(ResourceType.BackGround, 10f), // UI라 계수가 큼 슬라이더 50 -> 500px
            };

            _cache = null;
        }

        /// <summary>
        /// TypeEntry default 값 생성
        /// </summary>
        private TypeEntry CreateDefaultType(ResourceType type, float positionScale)
        {
            return new TypeEntry
            {
                Type = type,
                PositionScale = positionScale,
                Channels = new List<ChannelEntry>
                {
                    DefaultChannel(TransformProperty.Position, TransformAxis.X, -100f, 100f),
                    DefaultChannel(TransformProperty.Position, TransformAxis.Y, -100f, 100f),
                    DefaultChannel(TransformProperty.Position, TransformAxis.Z, -100f, 100f),
                    DefaultChannel(TransformProperty.Rotation, TransformAxis.X, -180f, 180f),
                    DefaultChannel(TransformProperty.Rotation, TransformAxis.Y, -180f, 180f),
                    DefaultChannel(TransformProperty.Rotation, TransformAxis.Z, -180f, 180f),
                    DefaultChannel(TransformProperty.Scale, TransformAxis.X, -2f, 2f), // 2^-2 ~ 2^2 = 0.25배 ~ 4배
                    DefaultChannel(TransformProperty.Scale, TransformAxis.Y, -2f, 2f),
                    DefaultChannel(TransformProperty.Scale, TransformAxis.Z, -2f, 2f),
                },
            };
        }

        /// <summary>
        /// <see cref="CreateDefaultType"/> 생성자 가독성을 위한 서브 생성자
        /// </summary>
        private ChannelEntry DefaultChannel(TransformProperty property, TransformAxis axis, float min, float max)
        {
            return new ChannelEntry { Property = property, Axis = axis, Min = min, Max = max };
        }
    }
}
