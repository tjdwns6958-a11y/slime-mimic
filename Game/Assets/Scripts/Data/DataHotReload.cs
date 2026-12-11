using System.IO;
using UnityEngine;

namespace Slime
{
    /// <summary>
    /// 게임 어디서나 쓰는 데이터 저장소를 만들고 프레임마다 핫리로드를 돌리는 얇은 연결 (에디터와 개발 빌드에서만 폴링).
    /// 로직은 순수 C#(DataStore)에 있다.
    /// </summary>
    public class DataHotReload : MonoBehaviour
    {
        static DataStore store;

        public static string DataDir => Path.Combine(Application.streamingAssetsPath, "Data");

        public static DataStore Store
        {
            get
            {
                if (store == null) store = new DataStore(DataDir);
                return store;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            store = null;   // 도메인 리로드를 끈 에디터에서도 새로 읽는다
            if (!Directory.Exists(DataDir)) return;
            var go = new GameObject("DataHotReload");
            DontDestroyOnLoad(go);
            go.AddComponent<DataHotReload>();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void Update() => Store.Tick(Time.unscaledDeltaTime);
#endif
    }
}
