using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiveAppCore
{
    /// <summary>
    /// Scene 로더 Class
    /// </summary>
    public class SceneLoadController : MonoBehaviour
    {
        private const string SCENE_UI = "LiveAppUI";
        private const string SCENE_UI_PC = "LiveAppUI_PC";

        private void Awake()
        {
            LoadSceneProcess();
        }

        private void LoadSceneProcess()
        {
#if UNITY_EDITOR && UNITY_IPHONE // TODO 가라 Flag. PC용 빌드 스크립트 추가 시 수정 예정. @Choi 26.12.14
            SceneManager.LoadScene( SCENE_UI, LoadSceneMode.Additive );
#else
            SceneManager.LoadScene( SCENE_UI_PC, LoadSceneMode.Additive );
#endif
        }
    }
}