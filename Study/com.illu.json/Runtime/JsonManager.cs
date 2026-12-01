using System.IO;
using LitJson;
using ManagerOfManagers.Core;
using UnityEngine;

namespace Illu.Json
{
    /// <summary>选择读写 JSON 时使用的序列化方式。</summary>
    public enum JsonType
    {
        JsonUtlity,
        LitJson,
    }

    /// <summary>将游戏数据保存为 JSON，并从现有存档恢复数据对象。</summary>
    public class JsonManager : Singleton<JsonManager>
    {
        /// <summary>由 Singleton 创建存档管理器。</summary>
        private JsonManager() { }

        /// <summary>把依赖存档的 Manager 排在 JSON 管理器之后。</summary>
        public override int Order => 10;

        #region 存档读写
        /// <summary>将数据序列化并写到 Unity 的持久化数据目录。</summary>
        /// <param name="data">要保存的数据对象。</param>
        /// <param name="fileName">存档名称，省略 .json 后缀。</param>
        /// <param name="type">序列化方式，默认为 LitJson。</param>
        public void SaveData(object data, string fileName, JsonType type = JsonType.LitJson)
        {
            string path = Application.persistentDataPath + "/" + fileName + ".json";
            string jsonStr = "";
            switch (type)
            {
                case JsonType.JsonUtlity:
                    jsonStr = JsonUtility.ToJson(data);
                    break;
                case JsonType.LitJson:
                    jsonStr = JsonMapper.ToJson(data);
                    break;
            }

            File.WriteAllText(path, jsonStr);
        }

        /// <summary>先读取 StreamingAssets 下的同名文件，再尝试持久化数据目录。</summary>
        /// <typeparam name="T">要恢复的存档类型。</typeparam>
        /// <param name="fileName">存档名称，省略 .json 后缀。</param>
        /// <param name="type">反序列化方式，需与文件的写入方式匹配。</param>
        /// <returns>读取到的数据对象。两个目录都找不到该文件时返回新对象。</returns>
        public T LoadData<T>(string fileName, JsonType type = JsonType.LitJson) where T : new()
        {
            string path = Application.streamingAssetsPath + "/" + fileName + ".json";
            // 缺少内置文件时，再查可写的存档目录。
            if (!File.Exists(path))
                path = Application.persistentDataPath + "/" + fileName + ".json";
            if (!File.Exists(path))
                return new T();

            string jsonStr = File.ReadAllText(path);
            T data = default(T);
            switch (type)
            {
                case JsonType.JsonUtlity:
                    data = JsonUtility.FromJson<T>(jsonStr);
                    break;
                case JsonType.LitJson:
                    data = JsonMapper.ToObject<T>(jsonStr);
                    break;
            }

            return data;
        }
        #endregion
    }
}
