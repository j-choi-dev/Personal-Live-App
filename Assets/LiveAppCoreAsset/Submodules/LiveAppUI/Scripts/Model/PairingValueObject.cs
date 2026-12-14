

namespace LiveAppUI.Model
{
    /// <summary>
    /// UI계층용 iPhone측 Pairing 상태 enum <see cref="StudioNetworkSDK.Application.FaceLinkClientState"/>와 매핑 중
    /// </summary>
    public enum PairingClientStatus
    {
        Idle = 0,
        Connecting = 1,
        Reconnecting = 2,
        ConnectedButNoFace = 3,
        ConnectedTracking = 4,
    }

    /// <summary>
    /// UI계층용 Pairing 상태 enum <see cref="StudioNetworkSDK.Application.FaceLinkHostState"/>와 매핑 중
    /// </summary>
    /// <remarks>
    /// Connected만 세 가지로 나뉨
    /// </remarks>
    public enum PairingHostStatus
    {
        Idle = 0,                   //꺼져 있음 - 표시등 회색
        Hosting = 1,                //대기 중   - 표시등 노랑색
        ConnectedButNoData = 2,     //연결됨. 프레임은 안 들어옴 - 표시등 노랑색
        ConnectedButNoFace = 3,     //프레임은 들어오지만 얼굴이 안 보임 - 표시등 초록색
        ConnectedTracking = 4, //정상. 프레임 수신 + 얼굴 감지 o  - 표시등 초록색
    }
}
