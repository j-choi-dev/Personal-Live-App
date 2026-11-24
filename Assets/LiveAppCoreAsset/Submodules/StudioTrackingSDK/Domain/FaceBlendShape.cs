
namespace StudioTrackingSDK.Domain
{
    /// <summary>
    /// FaceBlendShape 종류 (ARKit 52개와 동일한 네이밍)
    /// </summary>
    /// <remarks>
    /// 값은 UDP 전송 순서로도 쓰이므로 기존 값을 바꾸거나 중간 삽입 금지
    /// 추가 시 마지막에 추가할 것
    /// ARKit 전용 enum이 iOS에서만 지원되므로 다른 플랫폼은 해당 enum을 사용할 것
    /// </remarks>
    public enum  FaceBlendShape
    {
        //눈썹
        BrowDownLeft = 0,
        BrowDownRight = 1,
        BrowInnerUp = 2,
        BrowOuterUpLeft = 3,
        BrowOuterUpRight = 4,

        //볼
        CheekPuff = 5,
        CheekSquintLeft = 6,
        CheekSquintRight = 7,

        //눈
        EyeBlinkLeft = 8,
        EyeBlinkRight = 9,
        EyeLookDownLeft = 10,
        EyeLookDownRight = 11,
        EyeLookInLeft = 12,
        EyeLookInRight = 13,
        EyeLookOutLeft = 14,
        EyeLookOutRight = 15,
        EyeLookUpLeft = 16,
        EyeLookUpRight = 17,
        EyeSquintLeft = 18,
        EyeSquintRight = 19,
        EyeWideLeft = 20,
        EyeWideRight = 21,

        //턱
        JawForward = 22,
        JawLeft = 23,
        JawOpen = 24,
        JawRight = 25,

        //입
        MouthClose = 26,
        MouthDimpleLeft = 27,
        MouthDimpleRight = 28,
        MouthFrownLeft = 29,
        MouthFrownRight = 30,
        MouthFunnel = 31,
        MouthLeft = 32,
        MouthLowerDownLeft = 33,
        MouthLowerDownRight = 34,
        MouthPressLeft = 35,
        MouthPressRight = 36,
        MouthPucker = 37,
        MouthRight = 38,
        MouthRollLower = 39,
        MouthRollUpper = 40,
        MouthShrugLower = 41,
        MouthShrugUpper = 42,
        MouthSmileLeft = 43,
        MouthSmileRight = 44,
        MouthStretchLeft = 45,
        MouthStretchRight = 46,
        MouthUpperUpLeft = 47,
        MouthUpperUpRight = 48,

        //코
        NoseSneerLeft = 49,
        NoseSneerRight = 50,

        //혀
        TongueOut = 51,
    }

}

