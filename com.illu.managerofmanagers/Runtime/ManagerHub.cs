using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace ManagerOfManagers.Core
{
    /// <summary>按 Order 初始化、更新和释放游戏登记的 Manager。</summary>
    [DefaultExecutionOrder(-1000)]
    public abstract class ManagerHub : MonoSingleton<ManagerHub>
    {
        #region 注册表
        /// <summary>记录游戏登记的 Manager，启动时按 Order 排序。</summary>
        private readonly List<IManager> _managers = new List<IManager>(16);

        /// <summary>缓存注册表的只读视图。</summary>
        ReadOnlyCollection<IManager> _readonlyManager;

        /// <summary>提供当前注册表的只读视图。</summary>
        public IReadOnlyList<IManager> Managers => _readonlyManager ??= _managers.AsReadOnly();

        /// <summary>Hub 自身的顺序值，用于实现基类的接口约定。</summary>
        public override int Order => 0;

        /// <summary>由游戏子类调用 <see cref="Register"/>，登记本次启动所需的 Manager。</summary>
        protected abstract void RegisterManagers();

        /// <summary>将 Manager 加入注册表。遍历期间暂停登记，同一个 Order 只保留先登记者。</summary>
        /// <param name="manager">游戏要交给 Hub 调度的 Manager 实例。</param>
        protected void Register(IManager manager)
        {
            if (manager == null)
            {
                Debug.LogError($"[{GetType().Name}] 正在尝试注册空manager");
                return;
            }

            if (_iterating)
            {
                Debug.LogError($"[{GetType().Name}]尝试在Tick/LateTick/Dispose时候注册[{manager.GetType().Name}]");
                return;
            }

            if (_managers.Contains(manager))
            {
                return;
            }

            foreach (var m in _managers)
            {
                if (m.Order == manager.Order)
                {
                    Debug.LogError($"[{GetType().Name}] [{manager.GetType().Name}]的Order和列表中[{m.GetType().Name}]的Order冲突");
                    return;
                }
            }

            _managers.Add(manager);
        }

        /// <summary>按 Order 比较两个 Manager 的先后顺序。</summary>
        /// <param name="a">参与比较的第一个 Manager。</param>
        /// <param name="b">参与比较的第二个 Manager。</param>
        /// <returns>a 排在前面时为负数，顺序相同时为零，排在后面时为正数。</returns>
        static int CompareOrder(IManager a, IManager b) => a.Order.CompareTo(b.Order);
        #endregion

        #region 状态情况
        /// <summary>正在遍历注册表更新或释放 Manager 时为 true。</summary>
        bool _iterating;

        /// <summary>正在登记或初始化 Manager 时为 true。</summary>
        bool _booting;

        /// <summary>Manager 初始化完成并可以接收帧更新时为 true。</summary>
        bool _running;

        /// <summary>已提示 Hub 未完成初始化时为 true。</summary>
        bool _warnedNotBooted;
        #endregion

        #region Unity 生命周期
        /// <summary>确立单例身份后，让 Hub 跨场景保留。</summary>
        protected override void OnSingletonAwake()
        {
            DontDestroyOnLoad(gameObject);
        }

        /// <summary>登记 Manager，按 Order 升序初始化，完成后开始接收帧更新。</summary>
        protected virtual void Start()
        {
            if (_running || _booting) return;

            _booting = true;
            try
            {
                RegisterManagers();
                _managers.Sort(CompareOrder);

                // 按顺序让依赖的 Manager 先准备好。
                for (int i = 0; i < _managers.Count; i++)
                    _managers[i].OnInit();
            }
            finally
            {
                _booting = false;
            }

            _running = true;
        }

        /// <summary>启动完成后派发本帧更新，否则提示初始化未完成。</summary>
        void Update()
        {
            if (!_running)
            {
                WarnIfNotBooted();
                return;
            }

            Tick(Time.deltaTime, late: false);
        }

        /// <summary>启动完成后派发本帧晚更新。</summary>
        void LateUpdate()
        {
            if (!_running) return;

            Tick(Time.deltaTime, late: true);
        }

        /// <summary>停止帧更新，逆序释放 Manager，最后交给基类清理单例引用。</summary>
        protected override void OnDestroy()
        {
            _running = false;

            _iterating = true;
            try
            {
                // 先释放依赖方。跳过 Unity 已销毁的组件。
                for (int i = _managers.Count - 1; i >= 0; i--)
                {
                    if (_managers[i] is Object o && o == null) continue;

                    _managers[i].OnDispose();
                }
            }
            finally
            {
                _iterating = false;
                _managers.Clear();
            }

            base.OnDestroy();
        }

        /// <summary>按注册表顺序派发一次更新或晚更新。</summary>
        /// <param name="dt">上一帧到当前帧的时间间隔，单位为秒。</param>
        /// <param name="late">为 true 时派发晚更新，为 false 时派发更新。</param>
        void Tick(float dt, bool late)
        {
            _iterating = true;
            try
            {
                // 遍历期间拦住新的登记，保持列表顺序。
                for (int i = 0; i < _managers.Count; i++)
                {
                    if (late)
                        _managers[i].OnLateTick(dt);
                    else
                        _managers[i].OnTick(dt);
                }
            }
            finally
            {
                _iterating = false;
            }
        }

        /// <summary>首次发现 Hub 进入更新时还未完成初始化，记录一条错误。</summary>
        void WarnIfNotBooted()
        {
            if (_warnedNotBooted) return;

            _warnedNotBooted = true;
            Debug.LogError(
                $"[{GetType().Name}] 已经进入 Update 但没有完成初始化。" +
                "通常是子类覆写了 Start() 却没有调用 base.Start()。");
        }
        #endregion
    }
}
