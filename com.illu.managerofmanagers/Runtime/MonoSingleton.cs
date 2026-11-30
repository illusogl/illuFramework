using UnityEngine;

namespace ManagerOfManagers.Core
{
    /// <summary>供场景中的 MonoBehaviour Manager 确立单例的基类。</summary>
    /// <typeparam name="T">继承此基类的具体 Manager 类型。</typeparam>
    [DisallowMultipleComponent]
    public abstract class MonoSingleton<T> : MonoBehaviour, IManager where T : MonoSingleton<T>
    {
        #region 单例
        /// <summary>当前被认作单例的组件。</summary>
        private static T _instance;

        /// <summary>获取当前组件引用。</summary>
        public static T Instance => _instance;

        /// <summary>当前组件可用时为 true。</summary>
        public static bool Exists => _instance != null;

        /// <summary>优先使用现有组件，场景中找不到时创建对象并挂载组件。</summary>
        /// <param name="goName">新对象的名称。为空时使用组件类型名。</param>
        /// <returns>当前已有、从场景找到或刚创建的组件。</returns>
        public static T Ensure(string goName = null)
        {
            if (_instance != null) return _instance;

            _instance = FindAnyObjectByType<T>(FindObjectsInactive.Include);
            if (_instance != null) return _instance;

            var go = new GameObject(string.IsNullOrEmpty(goName) ? typeof(T).Name : goName);
            return go.AddComponent<T>();
        }

        /// <summary>确立单例身份，发现重复组件时移除后来者。</summary>
        protected virtual void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Debug.LogError($"[{typeof(T).Name}] 场景中存在多个实例，已移除 {name} 上的本个重复组件。", this);
                Destroy(this);

                // Destroy 延迟执行，立即结束当前组件的 Awake。
                return;
            }

            _instance = (T)this;
            OnSingletonAwake();
        }

        /// <summary>确立单例身份后调用，供派生组件做准备。</summary>
        protected virtual void OnSingletonAwake() { }

        /// <summary>销毁的是当前单例时，清空组件引用。</summary>
        protected virtual void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
        #endregion

        #region 激活状态
        /// <summary>当前 Manager 处于激活状态时为 true。</summary>
        public bool IsActive { get; private set; } = true;

        /// <summary>切换当前 Manager 的激活状态。子类可在更新时读取该状态。</summary>
        /// <param name="active">为 true 时激活，为 false 时失活。</param>
        public void SetActive(bool active)
        {
            if (IsActive == active) return;

            IsActive = active;
            if (active)
                OnActivate();
            else
                OnDeactivate();
        }

        /// <summary>由失活切换为激活时调用。</summary>
        protected virtual void OnActivate() { }

        /// <summary>由激活切换为失活时调用。</summary>
        protected virtual void OnDeactivate() { }
        #endregion

        #region Manager 生命周期
        /// <summary>由具体 Manager 指定调度顺序。</summary>
        public abstract int Order { get; }

        /// <summary>在 Hub 启动时准备当前 Manager。</summary>
        public virtual void OnInit() { }

        /// <summary>接收 Hub 派发的帧更新。</summary>
        /// <param name="dt">本帧的时间间隔，单位为秒。</param>
        public virtual void OnTick(float dt) { }

        /// <summary>接收 Hub 派发的帧晚更新。</summary>
        /// <param name="dt">本帧的时间间隔，单位为秒。</param>
        public virtual void OnLateTick(float dt) { }

        /// <summary>在 Hub 退出时释放当前 Manager 使用的资源。</summary>
        public virtual void OnDispose() { }
        #endregion
    }
}
