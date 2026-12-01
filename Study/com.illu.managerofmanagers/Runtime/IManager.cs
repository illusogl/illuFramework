namespace ManagerOfManagers.Core
{
    /// <summary>定义 Hub 调度 Manager 时使用的顺序和回调。</summary>
    public interface IManager
    {
        /// <summary>初始化和更新按此值升序执行，释放时按降序执行。</summary>
        int Order { get; }

        /// <summary>由 Hub 在启动时调用，准备更新所需的数据和资源。</summary>
        void OnInit();

        /// <summary>由 Hub 在每帧的 Update 阶段调用。</summary>
        /// <param name="dt">上一帧到当前帧的时间间隔，单位为秒。</param>
        void OnTick(float dt);

        /// <summary>由 Hub 在每帧的 LateUpdate 阶段调用。</summary>
        /// <param name="dt">上一帧到当前帧的时间间隔，单位为秒。</param>
        void OnLateTick(float dt);

        /// <summary>由 Hub 在退出时调用，释放 Manager 使用的资源。</summary>
        void OnDispose();
    }
}
