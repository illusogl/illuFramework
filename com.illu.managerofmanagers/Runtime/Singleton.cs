using System;

namespace ManagerOfManagers.Core
{
    /// <summary>供普通 C# Manager 按需创建单例的基类。</summary>
    /// <typeparam name="T">继承此基类的具体 Manager 类型。</typeparam>
    public abstract class Singleton<T> : IManager where T : Singleton<T>
    {
        #region 单例
        /// <summary>保存延迟创建实例的包装器。</summary>
        private static Lazy<T> _lazy = Create();

        /// <summary>获取单例，首次访问时调用 T 的无参构造函数。</summary>
        public static T Instance => _lazy.Value;

        /// <summary>单例已经创建时为 true。</summary>
        public static bool Exists => _lazy.IsValueCreated;

        /// <summary>供具体 Manager 调用的基类构造函数。</summary>
        protected Singleton() { }

        /// <summary>释放已创建的实例，下次访问时重新创建。</summary>
        public static void ResetInstance()
        {
            if (_lazy.IsValueCreated) _lazy.Value.OnDispose();

            _lazy = Create();
        }

        /// <summary>为 T 准备延迟创建实例的包装器。</summary>
        /// <returns>首次读取 Value 时调用 T 的无参构造函数的包装器。</returns>
        private static Lazy<T> Create()
        {
            return new Lazy<T>(() =>
            {
                try
                {
                    // 支持具体 Manager 使用私有无参构造函数。
                    return (T)Activator.CreateInstance(typeof(T), nonPublic: true);
                }
                catch (MissingMethodException e)
                {
                    throw new InvalidOperationException(
                        $"{typeof(T).Name} 需要一个无参构造函数（private 也可以）。", e);
                }
            }, System.Threading.LazyThreadSafetyMode.ExecutionAndPublication);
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
