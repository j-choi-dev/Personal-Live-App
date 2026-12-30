using LiveAppUI.Presenter;
using System;
using System.Collections.Generic;
using UniRx;
using UnityEngine;

namespace LiveAppUI.View
{
    public class ConfigMenuView : MonoBehaviour, IConfigMenuView
    {
        [SerializeField] protected ObservableButton _closeButton = null;
        [SerializeField] protected ObservableButton _cancleButton = null;
        [SerializeField] private ButtonViewPair _obsViewPair = null;
        [SerializeField] private ButtonViewPair _youtubeViewPair = null;
        // 내장 OBS Agent 설정 탭 (ConfigMenuView_PC 전용. 모바일 Prefab 에서는 비워둔다)
        [SerializeField] private ButtonViewPair _agentViewPair = null;

        private int _selectedIndex = -1;

        public IObservable<Unit> OnClickClose => _closeButton.OnClick;

        public IObservable<Unit> OnClickCancle => _cancleButton.OnClick;

        public bool IsActive => gameObject.activeSelf;

        private void Awake()
        {
            foreach (var pair in TabPairs())
            {
                var target = pair;
                target.button.OnClick
                    .Subscribe(_ => ShowTab(target))
                    .AddTo(this);
            }

            _closeButton.OnClick
                .Subscribe(arg => gameObject.SetActive(false))
                .AddTo(this);

            if (_cancleButton == null)
            {
                return;
            }
            _cancleButton.OnClick
                .Subscribe(arg => gameObject.SetActive(false))
                .AddTo(this);
        }

        private void Start()
        {
            ShowTab(_obsViewPair);
        }

        /// <summary>
        /// 지정한 탭의 View 만 활성화
        /// </summary>
        private void ShowTab(ButtonViewPair target)
        {
            foreach (var pair in TabPairs())
            {
                pair.view.SetActive(pair == target);
            }
        }

        private IEnumerable<ButtonViewPair> TabPairs()
        {
            if (_obsViewPair != null) yield return _obsViewPair;
            if (_youtubeViewPair != null) yield return _youtubeViewPair;
            if (_agentViewPair != null) yield return _agentViewPair;
        }

        public void SetActive(bool isActive)
        {
            gameObject.SetActive(isActive);
        }
    }
}
