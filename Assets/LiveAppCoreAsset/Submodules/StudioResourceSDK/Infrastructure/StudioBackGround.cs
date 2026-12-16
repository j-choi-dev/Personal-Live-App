using StudioResourceSDK.Domain;
using UnityEngine;
using UnityEngine.UI;
using UniRx;
using System;

namespace StudioResourceSDK.Infrastructure
{
    public class StudioBackGround : MonoBehaviour, IBackground, ITransformData
    {
        [SerializeField] private RectTransform viewport;
        [SerializeField] private RectTransform imageRect;
        [SerializeField] private Image image;
        /// <summary>Inspector 조작 대상 -> 프리팹 root 연결</summary>
        [SerializeField] private Transform _transformPivot = null;

        public string ID { get; private set; }
        //----------------------------------------------ITransformData Field
        public Transform TransformPivot => _transformPivot;
        public bool CanTransform => _transformPivot != null;

        private Subject<float> _onPositionXChanged = new Subject<float>();
        private Subject<float> _onPositionYChanged = new Subject<float>();
        private Subject<float> _onPositionZChanged = new Subject<float>();
        private Subject<float> _onRotationXChanged = new Subject<float>();
        private Subject<float> _onRotationYChanged = new Subject<float>();
        private Subject<float> _onRotationZChanged = new Subject<float>();
        private Subject<float> _onScaleXChanged = new Subject<float>();
        private Subject<float> _onScaleYChanged = new Subject<float>();
        private Subject<float> _onScaleZChanged = new Subject<float>();

        public IObservable<float> OnPositionXChanged => _onPositionXChanged;
        public IObservable<float> OnPositionYChanged => _onPositionYChanged;
        public IObservable<float> OnPositionZChanged => _onPositionZChanged;
        public IObservable<float> OnRotationXChanged => _onRotationXChanged;
        public IObservable<float> OnRotationYChanged => _onRotationYChanged;
        public IObservable<float> OnRotationZChanged => _onRotationZChanged;
        public IObservable<float> OnScaleXChanged => _onScaleXChanged;
        public IObservable<float> OnScaleYChanged => _onScaleYChanged;
        public IObservable<float> OnScaleZChanged => _onScaleZChanged;

        public float PositionX => _transformPivot.localPosition.x;
        public float PositionY => _transformPivot.localPosition.y;
        public float PositionZ => _transformPivot.localPosition.z;
        public float RotationX => _transformPivot.localEulerAngles.x;
        public float RotationY => _transformPivot.localEulerAngles.y;
        public float RotationZ => _transformPivot.localEulerAngles.z;
        public float ScaleX => _transformPivot.localScale.x;
        public float ScaleY => _transformPivot.localScale.y;
        public float ScaleZ => _transformPivot.localScale.z;
        //----------------------------------------------/ITransformData Field


        private void Awake()
        {
            InitTransform();
        }

        private void Start()
        {
            Init();
        }

        public void Init()
        {
            if( viewport == null || imageRect == null || image == null || image.sprite == null )
            {
                Debug.LogError( $"{ID} ... Background 설정이 올바르지 않습니다. Object={name}", this );
                return;
            }

            RectTransform rootRect = transform as RectTransform;

            //Start 이후로 Init을 호출하면 Transform 초기화 되니 주의
            if ( rootRect != null )
            {
                rootRect.anchoredPosition3D = Vector3.zero;
                rootRect.localScale = Vector3.one;
                rootRect.localRotation = Quaternion.identity;
            }

            viewport.localScale = Vector3.one;
            imageRect.localScale = Vector3.one;

            Vector3 viewportPosition = viewport.anchoredPosition3D;
            viewportPosition.z = 0f;
            viewport.anchoredPosition3D = viewportPosition;

            Canvas.ForceUpdateCanvases();

            float viewportWidth = viewport.rect.width;
            float viewportHeight = viewport.rect.height;
            float spriteWidth = image.sprite.rect.width;
            float spriteHeight = image.sprite.rect.height;

            if( viewportWidth <= 0f || viewportHeight <= 0f || spriteWidth <= 0f || spriteHeight <= 0f )
            {
                Debug.LogError( $"{ID} ... Background 크기가 올바르지 않습니다. Viewport={viewportWidth}x{viewportHeight}, Sprite={spriteWidth}x{spriteHeight}", this );
                return;
            }

            float viewportAspect = viewportWidth / viewportHeight;
            float spriteAspect = spriteWidth / spriteHeight;

            float targetWidth;
            float targetHeight;

            if( spriteAspect > viewportAspect )
            {
                targetHeight = viewportHeight;
                targetWidth = targetHeight * spriteAspect;
            }
            else
            {
                targetWidth = viewportWidth;
                targetHeight = targetWidth / spriteAspect;
            }

            imageRect.anchorMin = new Vector2( 0.5f, 0.5f );
            imageRect.anchorMax = new Vector2( 0.5f, 0.5f );
            imageRect.pivot = new Vector2( 0.5f, 0.5f );
            imageRect.localScale = Vector3.one;
            imageRect.localRotation = Quaternion.identity;
            imageRect.sizeDelta = new Vector2( targetWidth, targetHeight );
            imageRect.anchoredPosition3D = Vector3.zero;

            image.color = Color.white;

            Debug.Log( $"{ID} ... Background Layout :: RootZ={rootRect?.localPosition.z}, Viewport={viewportWidth}x{viewportHeight}, Sprite={spriteWidth}x{spriteHeight}, Result={targetWidth}x{targetHeight}" );
        }

        public void SetID(string id)
            => ID = id;

        public void SetPositionX(float positionX)
        {
            Vector3 position = _transformPivot.localPosition;
            if (Mathf.Approximately(position.x, positionX))
            {
                return;
            }

            position.x = positionX;
            _transformPivot.localPosition = position;
            _onPositionXChanged.OnNext(positionX);
        }
        public void SetPositionY(float positionY)
        {
            Vector3 position = _transformPivot.localPosition;
            if (Mathf.Approximately(position.y, positionY))
            {
                return;
            }

            position.y = positionY;
            _transformPivot.localPosition = position;
            _onPositionYChanged.OnNext(positionY);
        }
        public void SetPositionZ(float positionZ)
        {
            Vector3 position = _transformPivot.localPosition;
            if (Mathf.Approximately(position.z, positionZ))
            {
                return;
            }

            position.z = positionZ;
            _transformPivot.localPosition = position;
            _onPositionZChanged.OnNext(positionZ);
        }
        public void SetRotationX(float rotationX)
        {
            Vector3 rotation = _transformPivot.localEulerAngles;
            if (Mathf.Approximately(Mathf.DeltaAngle(rotation.x, rotationX), 0.0f))
            {
                return;
            }

            rotation.x = rotationX;
            _transformPivot.localRotation = Quaternion.Euler(rotation);
            _onRotationXChanged.OnNext(rotationX);
        }
        public void SetRotationY(float rotationY)
        {
            Vector3 rotation = _transformPivot.localEulerAngles;
            if (Mathf.Approximately(Mathf.DeltaAngle(rotation.y, rotationY), 0.0f))
            {
                return;
            }

            rotation.y = rotationY;
            _transformPivot.localRotation = Quaternion.Euler(rotation);
            _onRotationYChanged.OnNext(rotationY);
        }
        public void SetRotationZ(float rotationZ)
        {
            Vector3 rotation = _transformPivot.localEulerAngles;
            if (Mathf.Approximately(Mathf.DeltaAngle(rotation.z, rotationZ), 0.0f))
            {
                return;
            }

            rotation.z = rotationZ;
            _transformPivot.localRotation = Quaternion.Euler(rotation);
            _onRotationZChanged.OnNext(rotationZ);
        }
        public void SetScaleX(float scaleX)
        {
            Vector3 scale = _transformPivot.localScale;
            if (Mathf.Approximately(scale.x, scaleX))
            {
                return;
            }

            scale.x = scaleX;
            _transformPivot.localScale = scale;
            _onScaleXChanged.OnNext(scaleX);
        }
        public void SetScaleY(float scaleY)
        {
            Vector3 scale = _transformPivot.localScale;
            if (Mathf.Approximately(scale.y, scaleY))
            {
                return;
            }

            scale.y = scaleY;
            _transformPivot.localScale = scale;
            _onScaleYChanged.OnNext(scaleY);
        }
        public void SetScaleZ(float scaleZ)
        {
            Vector3 scale = _transformPivot.localScale;
            if (Mathf.Approximately(scale.z, scaleZ))
            {
                return;
            }

            scale.z = scaleZ;
            _transformPivot.localScale = scale;
            _onScaleZChanged.OnNext(scaleZ);
        }

        /// <summary>
        /// Transform 관련 Init
        /// </summary>
        /// <remarks> Init 실패 시 Transform만 작동 안 하고 레이아웃 초기 세팅에는 영향 없도록 분리하였음</remarks>
        private void InitTransform()
        {
            if(_transformPivot == null)
            {
                Debug.LogWarning($"[StudioBackGround] _transformPivot이 연결되지 않아서 Transform조작 불가 Name={name}", this);
            }
        }
        
    }
}
