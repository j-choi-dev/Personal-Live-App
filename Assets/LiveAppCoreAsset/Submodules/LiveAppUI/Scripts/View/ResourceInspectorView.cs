using LiveApp.UI;
using LiveApp.UI.Presenter;
using LiveAppCore;
using LiveAppUI.Domain;
using LiveAppUI.Presenter;
using System;
using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;

namespace LiveAppUI.View
{
    public class ResourceInspectorView : MonoBehaviour, ITransformInspectorView, IResourceRemoveView

    {
        [SerializeField] private ObservableButton _cancleButton = null;
        [SerializeField] private ObservableButton _closeButton = null;
        [SerializeField] private ObservableDropdown _server = null;
        [SerializeField] private ObservableDropdown _filter = null;
        [SerializeField] private ObservableDropdown _showMode = null;
        [SerializeField] private ListView _listView = null;
        [SerializeField] private ObservableButton _removeButton = null;
        [SerializeField] private List<TransformInspectorGroupView> _groups = new List<TransformInspectorGroupView>();
        private List<(string id, string name)> _currentItemList = new List<(string id, string name)>();
        private Dictionary<(InspectorTransformProperty, InspectorTransformAxis), TransformInspectorGroupView> _table =
            new Dictionary<(InspectorTransformProperty, InspectorTransformAxis), TransformInspectorGroupView>();

        public IObservable<Unit> OnClickClose => _closeButton.OnClick;

        public IObservable<Unit> OnClickCancle => _cancleButton.OnClick;

        public IObservable<int> OnServerChange => _server.OnValueChanged;

        public IObservable<int> OnFilterChanged => _filter.OnValueChanged;

        public IObservable<int> OnShowModeChanged => _showMode.OnValueChanged;

        public IObservable<Unit> OnClickRemove => _removeButton.OnClick;

        public int CurrentServerIndex => _server.Value;
        public int CurrentFilterIndex => _filter.Value;
        public int CurrentShowModeIndex => _showMode.Value;

        public IReadOnlyList<string> CurrSelectedItemList => _listView.CurrentSelectedItemList;

        public IObservable<string> OnSelectedItemChanged => _listView.OnSelectedId;

        public bool IsActive => gameObject.activeSelf;

        private Subject<(InspectorTransformProperty property, InspectorTransformAxis axis, float value)> _onValueChanged
            = new Subject<(InspectorTransformProperty property, InspectorTransformAxis axis, float value)>();
        public IObservable<(InspectorTransformProperty property, InspectorTransformAxis axis, float value)> OnValueChanged => _onValueChanged;

        private Subject<bool> _onScaleLockChagned = new Subject<bool>();
        public IObservable<bool> OnScaleLockChanged => _onScaleLockChagned;


        private void Awake()
        {
            foreach (TransformInspectorGroupView group in _groups)
            {
                if (group == null)
                {
                    Debug.LogWarning($"[ResourceInspectorView] 그룹이 비어 있습니다.", this);
                    continue;
                }

                //그룹은 꺼진 상태일 수도 있으니 group의 Awake에 맡기지 않고 여기서 초기화
                group.Initialize();

                foreach (var key in group.Keys)
                {
                    if (_table.ContainsKey(key))
                    {
                        Debug.LogWarning($"[ResourceInspectorView] 여러 그룹에 중복 등록입니다. {key.Item1}.{key.Item2}", group);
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
                    .Subscribe(_onScaleLockChagned.OnNext)
                    .AddTo(this);
            }

            _closeButton.OnClick
                .Subscribe(_ => gameObject.SetActive(false))
                .AddTo(this);
        }

        private void Start()
        {
            gameObject.SetActive(true);
        }

        public void AddListItem(string id, string name)
            => _listView.AddItem(id, name);

        public void ClearList()
            => _listView.Clear();

        public void RemoveListItem(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return;
            }
            var item = _currentItemList.FirstOrDefault(arg => arg.id == id);
            _currentItemList.Remove(item);
            _listView.RemoveItem(id);
        }

        public void SetActive(bool isActive)
            => gameObject.SetActive(isActive);

        public void SetFilterList(IReadOnlyList<string> filters)
            => _filter.SetOptions(filters);
        public void SetFilterItem(int index)
            => _filter.SetValueWithoutNotify(index);

        public void SetResourceItemList(IReadOnlyList<(string id, string name)> list)
        {
            _listView.Clear();
            for (var i = 0; i < list.Count; i++)
            {
                _listView.AddItem(list[i].id, list[i].name);
            }
        }

        public void SetServerItem(int index)
            => _server.SetValueWithoutNotify(index);

        public void SetServerList(IReadOnlyList<string> servers)
            => _server.SetOptions(servers);

        public void SetShowModeWithoutNotify(string id, int serverIndex)
        {
            throw new NotImplementedException();
        }

        public void SetTitle(string title)
        {
            return;
        }

        public void UpdateValue(InspectorTransformProperty property, InspectorTransformAxis axis, float value)
        {
            if (_table.TryGetValue((property, axis), out TransformInspectorGroupView group) == false)
            {
                return;
            }

            group.UpdateValue(property, axis, value);
        }

        public void ShowChannel(InspectorTransformProperty property, InspectorTransformAxis axis, ValueRange range, float value)
        {
            if (_table.TryGetValue((property, axis), out TransformInspectorGroupView group) == false)
            {
                return;
            }

            group.Show(property, axis, range, value);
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
            _onScaleLockChagned.OnCompleted();
            _onScaleLockChagned.Dispose();
        }
    }
}
