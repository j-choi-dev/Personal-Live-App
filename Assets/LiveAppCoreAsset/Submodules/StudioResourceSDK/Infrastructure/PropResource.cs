using StudioCommonSDK.Domain;
using StudioResourceSDK.Domain;
using StudioNetworkSDK.Domain;
using System;
using UniRx;
using UnityEngine;

namespace StudioResourceSDK.Infrastructure
{
    public class PropResource : MonoBehaviour, IProp, ITransformData
    {
        [SerializeField] private Transform _transformPivot = null;  //프리팹에서 TransfomrPivot 연결

        //---------------------------------------------------------------------------------------ITransformData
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
        public float RotationX => GetRotationAngles().x;
        public float RotationY => GetRotationAngles().y;
        public float RotationZ => GetRotationAngles().z;
        public float ScaleX => _transformPivot.localScale.x;
        public float ScaleY => _transformPivot.localScale.y;
        public float ScaleZ => _transformPivot.localScale.z;

        //---------------------------------------------------------------------------------------/ITransformData

        //TODO @OH 26.12.22 추후 show필터를 통한 카메라 컬링 작업 시 구현
        //-----------------------------camera culling area
        private ResourceDisplayMode _displayMode = ResourceDisplayMode.Show;
        public ResourceDisplayMode DisplayMode => _displayMode;

        public IObservable<ResourceDisplayMode> OnDisplayModeChanged => Observable.Never<ResourceDisplayMode>();

        public void SetDisplayMode(ResourceDisplayMode mode)
        {
            Debug.LogWarning("[PropResource] SetDisplayMode는 아직 미구현 상태입니다.");
        }
        //-----------------------------/camera culling area

        /// <summary>
        /// 마지막으로 설정한 회전 각도 캐싱
        /// </summary>
        /// localEulerAngles는 같은 회전을 다양한 각도의 조합으로 돌려줄 수 있어서 설정한 각도를 그대로 캐싱하여 사용
        /// 캐싱으로 실제와 비교 갱신 처리 부분이 없으면 x축 +-90도 범위 벗어날 시 euler역산 문제 발생함 @OH 26.12.16
        private Vector3 _rotationAngles;
        private bool _hasRotationAngles = false;
        /// <summary>
        /// 캐시로 만든 회전과 실제 transform에 적용된 회전의 허용 오차범위
        /// </summary>
        /// 아래 변수값보다 크면 회전 값 갱신
        private const float RotationSyncTolerance = 0.1f;

        public string ID { get; private set; }
        public ServerType Server { get; private set; }
        public bool IsActive => gameObject.activeSelf;

        private Subject<bool> _onActiveChanged = new Subject<bool>();
        public IObservable<bool> OnActiveChanged => _onActiveChanged;

        public void SetID(string id)
        {
            if (string.IsNullOrEmpty(ID) == false)
            {
                Debug.LogWarning($"[PropResource] ID는 한 번만 설정할 수 있습니다. 현재={ID}, 요청={id}", this);
                return;
            }

            ID = id;
        }

        public void SetServer(ServerType server)
        {
            //서버는 한 번만 설정 가능
            if (Server != ServerType.None)
            {
                Debug.LogWarning($"[PropResource] Server는 한 번만 설정할 수 있습니다. 현재={Server}, 요청={server}", this);
                return;
            }
            if (server == ServerType.None)
            {
                Debug.LogWarning($"[PropResource] None은 서버로 설정할 수 없습니다.", this);
                return;
            }

            Server = server;
        }

        private void Awake()
        {
            Init();
        }

        public void Init()
        {
            Debug.Log($"Prop :: {ID} Init");

            if (CanTransform == false)
            {
                Debug.LogError($"[PropResource] _transformPivot이 연결되지 않아 Transform 조작이 불가합니다. Name={name}", this);
            }
        }
        public void SetActive(bool isActive)
        {
            if (gameObject.activeSelf == isActive)
            {
                return;
            }

            gameObject.SetActive(isActive);
            _onActiveChanged.OnNext(isActive);
        }

        //-----------------------------------------------------------------Transform methods
        //setter들은 실제로 값이 바뀌었을 때만 이벤트 발행하도록 했음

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
            Vector3 rotation = GetRotationAngles();
            if (Mathf.Approximately(Mathf.DeltaAngle(rotation.x, rotationX), 0.0f))
            {
                return;
            }

            rotation.x = rotationX;
            _rotationAngles = rotation;
            _transformPivot.localRotation = Quaternion.Euler(rotation);
            _onRotationXChanged.OnNext(rotationX);
        }
        public void SetRotationY(float rotationY)
        {
            Vector3 rotation = GetRotationAngles();
            if (Mathf.Approximately(Mathf.DeltaAngle(rotation.y, rotationY), 0.0f))
            {
                return;
            }

            rotation.y = rotationY;
            _rotationAngles = rotation;
            _transformPivot.localRotation = Quaternion.Euler(rotation);
            _onRotationYChanged.OnNext(rotationY);
        }
        public void SetRotationZ(float rotationZ)
        {
            Vector3 rotation = GetRotationAngles();
            if (Mathf.Approximately(Mathf.DeltaAngle(rotation.z, rotationZ), 0.0f))
            {
                return;
            }

            rotation.z = rotationZ;
            _rotationAngles = rotation;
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
        //-----------------------------------------------------------------/Transform methods

        /// <summary>회전 각도 체크</summary>
        /// <remarks>inspector 조작 외에 회전값이 변경되었으면 실제 값으로 캐시 재설정</remarks>
        private Vector3 GetRotationAngles()
        {
            Quaternion currRot = _transformPivot.localRotation;

            if (_hasRotationAngles == false
            || Quaternion.Angle(Quaternion.Euler(_rotationAngles), currRot) > RotationSyncTolerance)
            {
                _rotationAngles = _transformPivot.localEulerAngles;
                _hasRotationAngles = true;
            }

            return _rotationAngles;
        }
    }
}
