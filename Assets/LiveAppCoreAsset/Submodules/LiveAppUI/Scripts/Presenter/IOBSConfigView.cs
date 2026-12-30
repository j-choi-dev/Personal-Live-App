using System;

namespace LiveAppUI.Presenter
{
    public interface IOBSConfigView : IViewBase
    {
        IObservable<bool> OnConnectionChanged { get; }
        IObservable<bool> OnStreamingChanged { get; }
        IObservable<bool> OnRecordingChanged { get; }

        string EndPoint { get; }
        string AgentToken { get; }

        void SetEndPointWithoutNotify( string val );
        void SetAgentTokenWithoutNotify( string val );
        void SetLogText( string text );
        void AddLogText( string text );

        /// <summary>
        /// 별도 OBS Agent 앱 접속용 항목(Endpoint / Agent Token 입력) 표시 여부
        /// </summary>
        void SetRemoteAgentFieldsVisible(bool isVisible);
    }
}
