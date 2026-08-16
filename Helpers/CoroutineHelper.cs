using System.Collections;
using UnityEngine;

namespace GunMaster.Helpers
{
    /// <summary>
    /// 코루틴 실행을 위한 헬퍼 클래스
    /// MonoBehaviour가 아닌 클래스에서 코루틴을 실행하기 위해 사용됩니다.
    /// </summary>
    public class CoroutineHelper : MonoBehaviour
    {
        private static CoroutineHelper? _instance;

        /// <summary>
        /// 싱글톤 인스턴스 가져오기
        /// </summary>
        private static CoroutineHelper Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new GameObject("CoroutineHelper");
                    _instance = go.AddComponent<CoroutineHelper>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        /// <summary>
        /// 코루틴 시작
        /// </summary>
        public static Coroutine StartCoroutine(IEnumerator routine)
        {
            CoroutineHelper instance = Instance;
            return ((MonoBehaviour)instance).StartCoroutine(routine);
        }

        /// <summary>
        /// 코루틴 중지
        /// </summary>
        public static void StopCoroutine(Coroutine routine)
        {
            if (_instance != null && routine != null)
            {
                ((MonoBehaviour)_instance).StopCoroutine(routine);
            }
        }
    }
}
