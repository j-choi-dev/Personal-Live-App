using System;
using UnityEngine;
using ZXing;
using ZXing.QrCode;
using ZXing.QrCode.Internal;
using Object = UnityEngine.Object;

namespace LiveAppUI.View
{
    public class QRTextureGenerator : IDisposable
    {
        private readonly BarcodeWriter _writer;
        private readonly Texture2D _texture;

        public QRTextureGenerator(int size = 512)
        {
            _writer = new BarcodeWriter
            {
                Format = BarcodeFormat.QR_CODE,
                Options = new QrCodeEncodingOptions
                {
                    Width = size,
                    Height = size,
                    Margin = 2,                               
                    ErrorCorrection = ErrorCorrectionLevel.M, //일부가 가려지거나 반사돼도 복구해줌
                    CharacterSet = "UTF-8",
                },
            };

            _texture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                filterMode = FilterMode.Point,  //확대, 축소해도 칸 경계가 흐려지지 않도록 설정
                wrapMode = TextureWrapMode.Clamp,
            };
        }

        /// <summary>text를 QR로 그림</summary>
        /// <remarks> _texture에 덮어쓰고 그 텍스쳐를 반환</remarks>
        public Texture2D Draw(string text)
        {
            Color32[] pixels = _writer.Write(text);
            _texture.SetPixels32(pixels);
            _texture.Apply();
            return _texture;
        }

        /// <summary>
        /// Texture2D는 GC 관리 대상이 아니라서 다 쓰면 직접 dispose로 해제
        /// </summary>
        public void Dispose()
        {
            Object.Destroy(_texture);
        }

    }
}
