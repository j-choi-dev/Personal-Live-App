using Live2D.Cubism.Core;
using StudioCharacterSDK.Domain;
using StudioResourceSDK.Domain;
using StudioCommonSDK.Domain;
using System;
using System.Linq;
using UniRx;
using UnityEngine;
using StudioNetworkSDK.Domain;

namespace StudioCharacterSDK.Infrastructure
{
    public class StudioAvatar : MonoBehaviour, ICharacter, IFacialData, ILipSyncData, IBodyData, ITransformData
    {
        [SerializeField] private AvatarParameterPair _pair = null;
        [SerializeField] private CubismModel _avatar = null;
        [SerializeField] private CubismMoc _moc;
        [SerializeField] private Transform _transformPivot = null; //프리팹에서 AvatarPivot 연결

        private bool _isInitialized = false;
        private LipSyncVowelData _lipSyncValue;

        // Live2D 파라미터 멤버변수
        private CubismParameter _faceAngleX = null;
        private CubismParameter _faceAngleY = null;
        private CubismParameter _faceAngleZ = null;
        private CubismParameter _bodyAngleX = null;
        private CubismParameter _bodyAngleY = null;
        private CubismParameter _bodyAngleZ = null;
        private CubismParameter _leftEyeBlink = null;
        private CubismParameter _rightEyeBlink = null;
        private CubismParameter _eyeBallX = null;
        private CubismParameter _eyeBallY = null;
        private CubismParameter _mouthForm = null;
        private CubismParameter _mouthOpenY = null;

        // 얼굴 회전값 멤버변수
        private float _updateFaceAngleX;
        private float _updateFaceAngleY;
        private float _updateFaceAngleZ;

        // 눈동자 정보 멤버변수
        private float _updateLeftEye;
        private float _updateRightEye;

        // 눈동자 X 값 멤버변수
        private float _updateEyeballX;
        // 눈동자 Y 값 멤버변수
        private float _updateEyeballY;

        // 입술 정보 멤버변수
        private float _updateMouthForm;
        private float _updateMouthOpen;

        // 몸 회전값 멤버변수
        private float _updateBodyAngleX;
        private float _updateBodyAngleY;
        private float _updateBodyAngleZ;

        public bool IsInitialized => _isInitialized;

        public string ID { get; private set; }
        public ServerType Server { get; private set; }

        public bool IsActive => gameObject.activeSelf;

        public float FaceAngleX => _updateFaceAngleX;

        public float FaceAngleY => _updateFaceAngleY;

        public float FaceAngleZ => _updateFaceAngleZ;

        private Subject<float> _onChangeFaceAngleX = new Subject<float>();
        public IObservable<float> OnChangeFaceAngleX => _onChangeFaceAngleX;

        private Subject<float> _onChangeFaceAngleY = new Subject<float>();
        public IObservable<float> OnChangeFaceAngleY => _onChangeFaceAngleY;


        private Subject<float> _onChangeFaceAngleZ = new Subject<float>();
        public IObservable<float> OnChangeFaceAngleZ => _onChangeFaceAngleZ;

        public float EyeBallAngleX => _updateEyeballX;
        public float EyeBallAngleY => _updateEyeballY;
        public float EyeBlinkLeft => _updateLeftEye;
        public float EyeBlinkRight => _updateRightEye;


        private Subject<float> _onChangeEyeBallAngleX = new Subject<float>();
        public IObservable<float> OnChangeEyeBallAngleX => _onChangeEyeBallAngleX;


        private Subject<float> _onChangeEyeBallAngleY = new Subject<float>();
        public IObservable<float> OnChangeEyeBallAngleY => _onChangeEyeBallAngleY;


        private Subject<float> _onChangeEyeBlinkLeft= new Subject<float>();
        public IObservable<float> OnChangeEyeBlinkLeft => _onChangeEyeBlinkLeft;


        private Subject<float> _onChangeEyeBlinkRight = new Subject<float>();
        public IObservable<float> OnChangeEyeBlinkRight => _onChangeEyeBlinkRight;

        private Subject<LipSyncVowelData> _onChangeLipSync = new Subject<LipSyncVowelData>();
        public IObservable<LipSyncVowelData> OnChangeLipSync => _onChangeLipSync;

        public LipSyncVowelData LipSyncValue => _lipSyncValue;


        private Subject<float> _onChangeMouthForm = new Subject<float>();
        public IObservable<float> OnChangeMouthForm => _onChangeMouthForm;
        private Subject<float> _onChangeMouthOpen = new Subject<float>();
        public IObservable<float> OnChangeMouthOpen => _onChangeMouthOpen;

        public float BodyAngleX => _updateBodyAngleX;

        public float BodyAngleY => _updateBodyAngleY;

        public float BodyAngleZ => _updateBodyAngleZ;

        private Subject<float> _onChangeBodyAngleX = new Subject<float>();
        public IObservable<float> OnChangeBodyAngleX => _onChangeBodyAngleX;

        private Subject<float> _onChangeBodyAngleY = new Subject<float>();
        public IObservable<float> OnChangeBodyAngleY => _onChangeBodyAngleY;

        private Subject<float> _onChangeBodyAngleZ = new Subject<float>();
        public IObservable<float> OnChangeBodyAngleZ => _onChangeBodyAngleZ;

        private Subject<bool> _onActiveChanged = new Subject<bool>();
        public IObservable<bool> OnActiveChanged => _onActiveChanged;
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


        //TODO @OH 26.12.22 추후 show필터를 통한 카메라 컬링 작업 시 구현
        //-----------------------------camera culling area
        private ResourceDisplayMode _displayMode = ResourceDisplayMode.Show;
        public ResourceDisplayMode DisplayMode => _displayMode;

        public IObservable<ResourceDisplayMode> OnDisplayModeChanged => Observable.Never<ResourceDisplayMode>();

        public void SetDisplayMode(ResourceDisplayMode mode)
        {
            Debug.LogWarning("[StudioAvatar] SetDisplayMode는 아직 미구현 상태입니다.");
        }
        //-----------------------------/camera culling area


        private void Awake()
        {
            InitTransform();
            Init();
        }

        public void Init()
        {
            _isInitialized = false;

            if( _avatar == null )
            {
                Debug.LogError( $"[StudioAvatar] Init failed: _avatar is null. Name={name}", this );
                return;
            }

            if( _pair == null )
            {
                Debug.LogError( $"[StudioAvatar] Init failed: _pair is null. Name={name}", this );
                return;
            }

            if( _pair.ParameterPairs == null )
            {
                Debug.LogError( $"[StudioAvatar] Init failed: ParameterPairs is null. Name={name}", this );
                return;
            }

            try
            {
                InitCubismParameter();

                if( _faceAngleX == null ||
                    _faceAngleY == null ||
                    _faceAngleZ == null )
                {
                    return;
                }
                _isInitialized = true;
                Debug.Log( $"Init completed. FaceX={_faceAngleX.Id}, FaceY={_faceAngleY.Id}, FaceZ={_faceAngleZ.Id}", this );
            }
            catch( Exception exception )
            {
                Debug.LogError( $"Init exception. Name={name}, ParameterPairCount={_pair.ParameterPairs.Count}", this );

                Debug.LogException( exception, this );
            }
        }

        /// <summary>
        /// Transform 관련 Init
        /// </summary>
        /// <remarks>Init 실패 시 Transform만 작동 안 하고 다른 곳엔 실패 위험이 퍼지지 않도록 분리</remarks>
        private void InitTransform()
        {
            if(CanTransform == false)
            {
                Debug.LogWarning($"[StudioAvatar]_transformPivot이 연결되지 않아서 Transform조작 불가 Name={name}", this);
            }
        }

        /// <summary>
        /// 아바타의 모션 정보를 멤버 변수에 대입
        /// </summary>
        /// <param name="model"></param>
        public void InitCubismParameter()
        {    

            _faceAngleX = _avatar.Parameters.First( arg => arg.Id == _pair.ParameterPairs[( int )AvatarPartsParameter.FaceAngle_X].parameter.Id );
            _faceAngleY = _avatar.Parameters.First( arg => arg.Id == _pair.ParameterPairs[( int )AvatarPartsParameter.FaceAngle_Y].parameter.Id );
            _faceAngleZ = _avatar.Parameters.First( arg => arg.Id == _pair.ParameterPairs[( int )AvatarPartsParameter.FaceAngle_Z].parameter.Id );

            _leftEyeBlink = _avatar.Parameters.First( arg => arg.Id ==_pair.ParameterPairs[( int )AvatarPartsParameter.LeftEyeBlink].parameter.Id );
            _rightEyeBlink = _avatar.Parameters.First( arg => arg.Id == _pair.ParameterPairs[( int )AvatarPartsParameter.RightEyeBlink].parameter.Id );

            _eyeBallX = _avatar.Parameters.First( arg => arg.Id == _pair.ParameterPairs[( int )AvatarPartsParameter.EyeBallX].parameter.Id );
            _eyeBallY = _avatar.Parameters.First( arg => arg.Id == _pair.ParameterPairs[( int )AvatarPartsParameter.EyeBallY].parameter.Id );

            _mouthForm = _avatar.Parameters.First( arg => arg.Id == _pair.ParameterPairs[ ( int )AvatarPartsParameter.MouthForm ].parameter.Id );
            //_mouthOpenY = _avatar.Parameters.First( arg => arg.Id == _pair.ParameterPairs[ ( int )AvatarPartsParameter.MouthOpen_Y ].parameter.Id );

            _bodyAngleX = _avatar.Parameters.First( arg => arg.Id == _pair.ParameterPairs[ (int)AvatarPartsParameter.BodyAngle_X].parameter.Id);
            _bodyAngleY = _avatar.Parameters.First( arg => arg.Id == _pair.ParameterPairs[ (int)AvatarPartsParameter.BodyAngle_Y].parameter.Id);
            _bodyAngleZ = _avatar.Parameters.First( arg => arg.Id == _pair.ParameterPairs[ (int)AvatarPartsParameter.BodyAngle_Z].parameter.Id);
        }

        public void SetFaceAngleX( float value )
        {
            _updateFaceAngleX = value;
            //UnityEngine.Debug.Log( $"SetFaceAngleX :: _updateFaceAngleX = {_updateFaceAngleX}" );
        }
        public void SetFaceAngleY( float value )
        {
            _updateFaceAngleY = value;
            //UnityEngine.Debug.Log( $"SetFaceAngleY :: _updateFaceAngleY = {_updateFaceAngleY}" );
        }
        public void SetFaceAngleZ( float value )
        {
            _updateFaceAngleZ = value;
            //UnityEngine.Debug.Log( $"SetFaceAngleZ :: _updateFaceAngleZ = {_updateFaceAngleZ}" );
        }

        public void SetEyeBlinkLeft( float value )
        {
            _updateLeftEye = value;
            //UnityEngine.Debug.Log( $"SetEyeBlinkLeft :: _updateLeftEye = {_updateLeftEye}" );
        }
        public void SetEyeBlinkRight( float value )
        {
            _updateRightEye = value;
            //UnityEngine.Debug.Log( $"SetEyeBlinkRight :: _updateRightEye = {_updateRightEye}" );
        }
        public void SetEyeBallAngleX( float value )
        {
            _updateEyeballX = value;
            //UnityEngine.Debug.Log( $"SetEyeBallAngleX :: _updateEyeballX = {_updateEyeballX}" );
        }
        public void SetEyeBallAngleY( float value )
        {
            _updateEyeballY = value;
            //UnityEngine.Debug.Log( $"SetEyeBallAngleY :: _updateEyeballY = {_updateEyeballY}" );
        }
        public void SetMouthForm( float value )
        {
            float clampedValue = Mathf.Clamp(value, -1f, 1f);

            if( Mathf.Abs( _updateMouthForm - clampedValue ) < 0.0001f )
            {
                return;
            }

            _updateMouthForm = clampedValue;
            _onChangeMouthForm.OnNext( clampedValue );
        }

        public void SetMouthOpen( float value )
        {
            float clampedValue = Mathf.Clamp01(value);

            if( Mathf.Abs( _updateMouthOpen - clampedValue ) < 0.0001f )
            {
                return;
            }

            _updateMouthOpen = clampedValue;
            _onChangeMouthOpen.OnNext( clampedValue );
        }

        public void SetBodyAngleX( float value ) => _updateBodyAngleX = value;
        public void SetBodyAngleY( float value ) => _updateBodyAngleY = value;
        public void SetBodyAngleZ( float value ) => _updateBodyAngleZ = value;

        public void SetActive(bool isActive)
        {
            if(gameObject.activeSelf == isActive)
            {
                return;
            }

            gameObject.SetActive(isActive);
            _onActiveChanged.OnNext(isActive);
        }

        private void ApplyLipSyncValue( LipSyncVowelData value )
        {
            // E, I가 강하면 양수 방향, O, U가 강하면 음수 방향, A는 형태상 중립이므로 포함X
            float mouthForm = (value.E + value.I) - (value.O + value.U);

            // 정규화된 모음 중 가장 강한 값을 사용. params 배열 할당을 피하기 위해 순차적으로 계산.
            float mouthOpen = value.A;
            mouthOpen = Mathf.Max( mouthOpen, value.E );
            mouthOpen = Mathf.Max( mouthOpen, value.I );
            mouthOpen = Mathf.Max( mouthOpen, value.O );
            mouthOpen = Mathf.Max( mouthOpen, value.U );

            SetMouthForm( mouthForm );
            SetMouthOpen( mouthOpen );
        }
        private bool _initializationErrorReported;
        private void LateUpdate()
        {
            if( _isInitialized == false )
            {
                return;
            }
            _faceAngleX.Value = _updateFaceAngleX;
            _faceAngleY.Value = _updateFaceAngleY;
            _faceAngleZ.Value = _updateFaceAngleZ;

            _leftEyeBlink.Value = _updateLeftEye;
            _rightEyeBlink.Value = _updateRightEye;

            _eyeBallX.Value = _updateEyeballX;
            _eyeBallY.Value = _updateEyeballY;

            _mouthForm.Value = _updateMouthForm;

            _bodyAngleX.Value = Mathf.Clamp( _updateBodyAngleX, _bodyAngleX.MinimumValue, _bodyAngleX.MaximumValue);
            _bodyAngleY.Value = Mathf.Clamp( _updateBodyAngleY, _bodyAngleY.MinimumValue, _bodyAngleY.MaximumValue);
            _bodyAngleZ.Value = Mathf.Clamp( _updateBodyAngleZ, _bodyAngleZ.MinimumValue, _bodyAngleZ.MaximumValue);
        }

        public void SetID( string id )
        {
            if(string.IsNullOrEmpty(ID) == false)
            {
                Debug.LogWarning($"[StudioAvatar] ID는 한 번만 설정할 수 있습니다. 현재={ID}, 요청={id}", this);
                return;
            }

            ID = id;
        }

        public void SetServer(ServerType server)
        {
            //서버는 한 번만 설정 가능
            if(Server != ServerType.None)
            {
                Debug.LogWarning($"[StudioAvatar] Server는 한 번만 설정할 수 있습니다. 현재={Server}, 요청={server}", this);
                return;
            }
            if(server == ServerType.None)
            {
                Debug.LogWarning($"[StudioAvatar] None은 서버로 설정할 수 없습니다.", this);
                return;
            }

            Server = server;
        }

        public void SetLipSync( LipSyncVowelData value )
        {
            _lipSyncValue = value;

            ApplyLipSyncValue( value );
            _onChangeLipSync.OnNext( value );
        }

        //-----------------------------------------------------------------Transform methods
        //setter들은 실제로 값이 바뀌었을 때만 이벤트 발행하도록 했음

        public void SetPositionX(float positionX)
        {
            Vector3 position = _transformPivot.localPosition;
            if(Mathf.Approximately(position.x, positionX) )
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
            if(Mathf.Approximately(scale.x, scaleX))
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
