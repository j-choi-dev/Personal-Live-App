using System;
using UniRx;

namespace LiveAppUI.Presenter
{
    /// <summary>
    /// OBS Agent exe 의 서버 / 연결 정보 / 메시지 화면
    /// </summary>
    public interface IObsAgentServerView : IViewBase
    {
        IObservable<Unit> OnClickRestartServer { get; }
        IObservable<Unit> OnClickTestObs { get; }
        IObservable<Unit> OnClickCopyConnectionInfo { get; }

        void SetEndpoint(string endpoint);
        void SetAgentToken(string agentToken);
        void SetRunningState(bool isServerRunning, bool isObsRunning);

        /// <summary>
        /// YouTube OAuth (youtubeAuth.bin) 사용 가능 상태 표시
        /// </summary>
        void SetYoutubeOAuthState(string stateText);

        /// <summary>
        /// 메시지 로그에 한 줄 추가 (오래된 줄은 자동으로 삭제)
        /// </summary>
        void AppendMessage(string message);

        void CopyToClipboard(string text);
        void SetInteractable(bool isInteractable);
    }
}
