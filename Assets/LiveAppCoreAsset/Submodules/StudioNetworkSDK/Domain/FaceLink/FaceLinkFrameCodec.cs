using StudioTrackingSDK.Domain;
using System;
using System.Buffers.Binary;

namespace StudioNetworkSDK.Domain
{
    /// <summary> faceLink UDP 프레임 바이트 변환 </summary>
    /// Frame 바이트 배치
    /// [0~3]   FaceId(int)
    /// [4~11]  CaptureTime(double)
    /// [12~27] HeadRotation x,y,z,w (float 4개)
    /// [28~39] HeadPosition x,y,z (float 3개)
    /// [40~247]BlendShapes(float 52개)
    public static class FaceLinkFrameCodec
    {
        public const int FrameBodySize =
             4 + 8 + (4 * 4) + (4 * 3) + (4 * FaceTrackingFrame.BlendShapeCount); // 248
        public const int FramePacketSize = FaceLinkPacketHeader.Size + FrameBodySize; // 264

        /// <param name="buffer">FramePacketSize 이상의 버퍼</param>
        /// <returns>write한 바이트 수</returns>
        public static int WriteFrame(byte[] buffer, uint sessionKey, uint seq, in FaceTrackingFrame frame)
        {

            //header
            var flags = frame.IsTracking ? FaceLinkPacketFlags.FaceTracking : FaceLinkPacketFlags.None;
            var header = FaceLinkPacketHeader.Create(FaceLinkMessageType.Frame, flags, sessionKey, seq);
            Span<byte> span = buffer.AsSpan(0, FramePacketSize);
            header.Write(span);

            int offset = FaceLinkPacketHeader.Size;
            WriteInt32(span, ref offset, frame.FaceId);
            WriteDouble(span, ref offset, frame.CaptureTime);
            //head rot
            WriteFloat(span, ref offset, frame.HeadRotation.x);
            WriteFloat(span, ref offset, frame.HeadRotation.y);
            WriteFloat(span, ref offset, frame.HeadRotation.z);
            WriteFloat(span, ref offset, frame.HeadRotation.w);
            //head pos
            WriteFloat(span, ref offset, frame.HeadPosition.x);
            WriteFloat(span, ref offset, frame.HeadPosition.y);
            WriteFloat(span, ref offset, frame.HeadPosition.z);
            //faceblendshapes
            for(int i = 0; i < FaceTrackingFrame.BlendShapeCount; i++)
            {
                WriteFloat(span, ref offset, frame.GetBlendShape( (FaceBlendShape)i ) );
            }

            return FramePacketSize;
        }


        /// <param name="packet">헤더를 포함한 패킷 전체</param>
        /// <param name="header"><see cref="FaceLinkPacketHeader.TryRead"/>로 먼저 읽은 헤더</param>
        /// <returns>형식에 맞지 않으면 false</returns>
        public static bool TryReadFrame(ReadOnlySpan<byte> packet, in FaceLinkPacketHeader header, out FaceTrackingFrame frame)
        {
            frame = default;

            if(header.Version != FaceLinkPacketHeader.CurrentVersion 
            || header.MessageType != FaceLinkMessageType.Frame 
            || packet.Length != FramePacketSize)
            {
                return false;
            }

            var body = packet.Slice(FaceLinkPacketHeader.Size, FrameBodySize);
            var offset = 0;

            var faceId = ReadInt32(body, ref offset);
            var captureTime = ReadDouble(body, ref offset);

            //얼굴 놓친 프레임은 이후 값들이 의미 없으므로 할당 안 하고 생성
            if(header.HasFlag(FaceLinkPacketFlags.FaceTracking) == false)
            {
                frame = FaceTrackingFrame.CreateLost(faceId, captureTime);
                return true;
            }

            var rot = new UnityEngine.Quaternion(
                ReadFloat(body, ref offset),
                ReadFloat(body, ref offset),
                ReadFloat(body, ref offset),
                ReadFloat(body, ref offset) );

            var pos = new UnityEngine.Vector3(
                ReadFloat(body, ref offset),
                ReadFloat(body, ref offset),
                ReadFloat(body, ref offset));

            //NaN, Inf처럼 깨진 값은 false
            if(IsFinite(rot) == false
            || double.IsNaN(captureTime) )
            {
                return false;
            }

            var blendShapes = new float[FaceTrackingFrame.BlendShapeCount];
            for(int i = 0; i < blendShapes.Length; i++)
            {
                blendShapes[i] = ReadFloat(body, ref offset);
            }

            frame = new FaceTrackingFrame(true, faceId, captureTime, rot, pos, blendShapes);
            return true;
        }

        private static void WriteInt32(Span<byte> span, ref int offset, int value)
        {
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(offset, 4), value);
            offset += 4;
        }

        private static void WriteFloat(Span<byte> span, ref int offset, float value)
        {
            //float의 비트를 그대로 int형태로 보고 write
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(offset, 4), BitConverter.SingleToInt32Bits(value));
            offset += 4;
        }

        private static void WriteDouble(Span<byte> span, ref int offset, double value)
        {
            BinaryPrimitives.WriteInt64LittleEndian(span.Slice(offset, 8), BitConverter.DoubleToInt64Bits(value));
            offset += 8;
        }

        private static int ReadInt32(ReadOnlySpan<byte> span, ref int offset)
        {
            var value = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(offset, 4));
            offset += 4;
            return value;
        }

        private static float ReadFloat(ReadOnlySpan<byte> span, ref int offset)
        {
            var value = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(offset, 4)));
            offset += 4;
            return value;
        }
        private static double ReadDouble(ReadOnlySpan<byte> span, ref int offset)
        {
            var value = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(span.Slice(offset, 8)));
            offset += 8;
            return value;
        }

        private static bool IsFinite(UnityEngine.Quaternion q)
        {
            return float.IsFinite(q.x) && float.IsFinite(q.y) && float.IsFinite(q.z) && float.IsFinite(q.w);
        }
    }
}
