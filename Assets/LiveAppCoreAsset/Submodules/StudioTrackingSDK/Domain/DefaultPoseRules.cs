using StudioTrackingSDK.Domain;
using System;
using UniRx;

namespace StudioTrackingSDK.Application
{

    /// <summary>
    /// 기본자세로 돌아가는 처리에서 face, eye, body쪽 동기화를 맞추기 위한 규칙들
    /// </summary>
    public class DefaultPoseRules
    {
        /// <summary>
        /// 얼굴 감지된 프레임이 해당 시간 동안 없으면 기본자세로 돌아감
        /// </summary>
        /// <remarks> tracking context에서 동일하게 사용해서 동시에 돌아가도록</remarks>
        public static readonly TimeSpan DefaultPoseDelay = TimeSpan.FromSeconds(0.5);

        /// <summary>기본 자세로 돌아가는 데 걸리는 시간</summary>
        public static readonly TimeSpan TransitionDuration = TimeSpan.FromSeconds(0.5);

        /// <summary>기본 자세로 돌아가야 함을 알림</summary>
        public IObservable<Unit> OnFaceLost { get; }

        public DefaultPoseRules(IFaceFrameSourceDomain frameSource)
        {
            //처음엔 TrackingContext에서 각각 구독하는 식으로 했는데 face,body,eye 세 개 기준 매 프레임 타이머 재예약이 180번 정도 일어나고
            //UniRx의 메인 스레드 스케쥴러가 예약 시 객체를 만들 수도 있고 이는 곧 GC부담으로 직결되는 문제라서 공통으로 뺐습니다.
            //해당 방식으로 변경 후 재예약이 프레임당 3번 -> 1번으로 줄었고 세 곳에서 같은 신호를 받으니 데이터 동기성도 챙길 수 있다고 봅니다. @OH 26.12.02
      
            //얼굴 감지된 프레임 필터링 -> 마지막 프레임 이후로 일정 시간 동안 안 오면 한 번 알림
            OnFaceLost = frameSource.OnFrame
                .Where(frame => frame.IsTracking)
                .Throttle(DefaultPoseDelay, Scheduler.MainThreadIgnoreTimeScale)
                .AsUnitObservable()
                .Share();
        }
    }
}
