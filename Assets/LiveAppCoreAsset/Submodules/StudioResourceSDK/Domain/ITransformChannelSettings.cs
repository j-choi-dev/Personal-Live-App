using System;
using System.Collections.Generic;
using System.Text;

namespace StudioResourceSDK.Domain
{
    /// <summary>
    /// 리소스 타입 별 Inspector 채널 값 설정(조절 가능한 property, 범위, 계수)
    /// </summary>
    public interface ITransformChannelSettings
    {
        /// <summary>
        /// type에 따라 조절 가능한 항목 목록. 없으면 빈 목록
        /// </summary>
        IReadOnlyList<TransformChannelInfo> GetChannels(ResourceType type);

        /// <summary>
        /// UI 라벨에 표시 단위 -> 로컬 단위 위치로 변환하는 계수. 설정 없으면 1
        /// </summary>
        float GetPositionScale(ResourceType type);
    }
}
