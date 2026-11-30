using System.Collections.Generic;
using ManagerOfManagers.Core;
using UnityEngine;

namespace Illu.UI
{
    /// <summary>持有跨场景的 Canvas，按面板类型创建、查找和关闭 UI。</summary>
    public class UIManager : Singleton<UIManager>
    {
        #region 状态情况
        /// <summary>以面板类名为键，记录当前已创建的面板。</summary>
        private readonly Dictionary<string, BasePanel> panelDic = new Dictionary<string, BasePanel>();

        /// <summary>初始化时从场景取得的 Canvas。</summary>
        private Transform canvasTrans;
        #endregion

        #region Manager 生命周期
        /// <summary>在存档与音频管理器之后初始化 UI。</summary>
        public override int Order => 20;

        /// <summary>查找启动场景中的 Canvas，让它在切换场景后继续可用。</summary>
        public override void OnInit()
        {
            GameObject canvas = GameObject.Find("Canvas");
            if (canvas == null)
            {
                Debug.LogError("[UIManager] 场景里没有名为 Canvas 的物体，UI 无法初始化。");
                return;
            }

            canvasTrans = canvas.transform;
            GameObject.DontDestroyOnLoad(canvasTrans.gameObject);
        }
        #endregion

        #region 面板管理
        /// <summary>显示指定类型的面板。已存在时复用原实例。</summary>
        /// <typeparam name="T">面板脚本类型，类名对应 Resources/UI 下的预制体名。</typeparam>
        /// <returns>当前显示的该类型面板。</returns>
        public T ShowPanel<T>() where T : BasePanel
        {
            string typeName = typeof(T).Name;
            if (panelDic.ContainsKey(typeName))
            {
                return panelDic[typeName] as T;
            }

            // 预制体按类名查找，创建后统一挂到 Canvas 下。
            GameObject panelObj = GameObject.Instantiate(Resources.Load<GameObject>("UI/" + typeName));
            panelObj.transform.SetParent(canvasTrans, false);
            T panel = panelObj.GetComponent<T>();
            panelDic.Add(typeName, panel);
            panel.ShowMe();
            return panel;
        }

        /// <summary>关闭指定类型的面板并移除它在管理器中的记录。</summary>
        /// <typeparam name="T">要关闭的面板脚本类型。</typeparam>
        /// <param name="isFade">为 true 时先播放淡出，为 false 时直接销毁。</param>
        public void HidePanel<T>(bool isFade = true) where T : BasePanel
        {
            string typeName = typeof(T).Name;
            if (panelDic.ContainsKey(typeName))
            {
                if (isFade)
                {
                    panelDic[typeName].HideMe(() =>
                    {
                        // 淡出完成后，再移除实例和对应记录。
                        GameObject.Destroy(panelDic[typeName].gameObject);
                        panelDic.Remove(typeName);
                    });
                }
                else
                {
                    GameObject.Destroy(panelDic[typeName].gameObject);
                    panelDic.Remove(typeName);
                }
            }
        }

        /// <summary>查找已经创建的指定类型面板。</summary>
        /// <typeparam name="T">要查找的面板脚本类型。</typeparam>
        /// <returns>已有的面板实例，找不到时返回 null。</returns>
        public T GetPanel<T>() where T : BasePanel
        {
            string typeName = typeof(T).Name;
            if (panelDic.ContainsKey(typeName))
            {
                return panelDic[typeName] as T;
            }
            return null;
        }
        #endregion
    }
}
