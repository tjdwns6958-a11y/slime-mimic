using System;
using UnityEngine;

namespace Slime
{
    // 데이터 읽기 코어(GameData.cs의 GameData, DataStore)는 UnityEngine을 쓰지 않는다 (후속 PR 2).
    // JSON 파서와 오류 로그는 주입받고, 유니티에서 쓰는 기본값(JsonUtility, Debug.LogError)은 이 파일에만 있다.
    // 시험과 게임은 인자 하나짜리 Load(dir), DataStore(dir)를 그대로 쓴다.

    public partial class GameData
    {
        /// <summary>폴더에서 여섯 파일을 읽는다 (파서는 JsonUtility).</summary>
        public static GameData Load(string dir) => Load(dir, UnityJson);

        public static object UnityJson(string json, Type type) => JsonUtility.FromJson(json, type);
    }

    public partial class DataStore
    {
        public DataStore(string directory) : this(directory, GameData.UnityJson, message => Debug.LogError(message)) { }
    }
}
