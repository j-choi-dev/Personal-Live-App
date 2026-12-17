using LiveAppCore;
using LiveAppUI.Domain;
using LiveAppUI.Presenter;
using System;
using System.Collections.Generic;
using UniRx;
using UnityEngine;

namespace LiveAppUI.View
{
    public class TransformInspectorView : MonoBehaviour, ITransformInspectorView
    {

        [SerializeField] private List<TransformInspectorGroupView> _groups = new List<TransformInspectorGroupView>();
        private Dictionary<(InspectorTransformProperty, InspectorTransformAxis), TransformInspectorGroupView> _table =
            new Dictionary<(InspectorTransformProperty, InspectorTransformAxis), TransformInspectorGroupView>();

        private Subject<(InspectorTransformProperty property, InspectorTransformAxis axis, float value)>   _onValueChanged =
            new Subject<(InspectorTransformProperty property, InspectorTransformAxis axis, float value)>();
        public IObservable<(InspectorTransformProperty property, InspectorTransformAxis axis, float value)> OnValueChanged => _onValueChanged;

        private Subject<bool> _onScaleLockChanged = new Subject<bool>();
        public IObservable<bool> OnScaleLockChanged => _onScaleLockChanged;

        private void Awake()
        {
            foreach (TransformInspectorGroupView group in _groups)
            {
                if (group == null)
                {
                    Debug.LogWarning($"[TransformInspectorView] 그룹이 비어 있습니다.", this);
                    continue;
                }

                //그룹은 꺼진 상태일 수도 있으니 group의 Awake에 맡기지 않고 여기서 초기화
                group.Initialize();

                foreach (var key in group.Keys)
                {
                    if (_table.ContainsKey(key))
                    {
                        Debug.LogWarning($"[TransformInspectorView] 여러 그룹에 중복 등록입니다. {key.Item1}.{key.Item2}", group);
                        continue;
                    }

                    _table.Add(key, group);
                }

                group.OnValueChanged
                    .Subscribe(_onValueChanged.OnNext)
                    .AddTo(this);
            }

            //scale 그룹의 토글을 비율 고정 토글로 사용
            if (TryGetScaleGroup(out TransformInspectorGroupView scaleGroup))
            {
                scaleGroup.OnLockChanged
                    .Subscribe(_onScaleLockChanged.OnNext)
                    .AddTo(this);
            }

            //시작은 대상 없음 상태
            ShowEmpty();
        }
        //------------------------------------implement---------------------------------

        public void UpdateValue(InspectorTransformProperty prop, InspectorTransformAxis axis, float value)
        {
            if (_table.TryGetValue((prop, axis), out TransformInspectorGroupView group) == false)
            {
                return;
            }

            group.UpdateValue(prop, axis, value);
        }

        public void ShowChannel(InspectorTransformProperty prop, InspectorTransformAxis axis, ValueRange range, float value)
        {
            if (_table.TryGetValue((prop, axis), out TransformInspectorGroupView group) == false)
            {
                return;
            }

            group.Show(prop, axis, range, value);
        }

        public void ShowEmpty()
        {
            foreach (TransformInspectorGroupView group in _groups)
            {
                if (group != null)
                {
                    group.Hide();
                }
            }
        }

        public void SetScaleLockWithoutNotify(bool isLocked)
        {
            if (TryGetScaleGroup(out TransformInspectorGroupView scaleGroup))
            {
                scaleGroup.SetLockWithoutNotify(isLocked);
            }
        }
        //------------------------------------implement---------------------------------
        /// <summary>scale 채널을 담당하는 그룹</summary>
        /// <remarks>x축 기준으로 찾음</remarks>
        private bool TryGetScaleGroup(out TransformInspectorGroupView group)
        {
            return _table.TryGetValue((InspectorTransformProperty.Scale, InspectorTransformAxis.X), out group);
        }

        private void OnDestroy()
        {
            _onValueChanged.OnCompleted();
            _onValueChanged.Dispose();
            _onScaleLockChanged.OnCompleted();
            _onScaleLockChanged.Dispose();
        }
    }
}
