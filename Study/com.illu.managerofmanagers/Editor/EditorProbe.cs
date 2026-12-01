using UnityEngine;
using UnityEditor;

namespace ManagerOfManagers.Editor
{
    public class EditorProbe
    {
        /// <summary>在 Unity 控制台输出当前选中资源的路径。</summary>
        public static void Ping() => Debug.Log(AssetDatabase.GetAssetPath(Selection.activeObject));
    }
}
