using System;
using UnityEngine.Playables;

namespace Illu.Camera
{
    /// <summary>记录一次场景相机组绑定，可以主动释放。</summary>
    public sealed class RigBinding : IDisposable
    {
        private Action<RigBinding> _release;

        /// <summary>记录释放这次相机组绑定的回调。</summary>
        /// <param name="release">由相机管理器提供的解绑函数。</param>
        internal RigBinding(Action<RigBinding> release)
        {
            _release = release;
        }

        /// <summary>释放这一次相机组绑定，可以重复调用。</summary>
        public void Dispose()
        {
            _release?.Invoke(this);
        }

        /// <summary>清掉回调，旧句柄随即失效。</summary>
        internal void Detach()
        {
            _release = null;
        }
    }

    /// <summary>持有一次临时镜头，释放时交还画面。</summary>
    public sealed class TemporaryCameraHandle : IDisposable
    {
        private Action<TemporaryCameraHandle> _release;

        // 记录本次借用的机位 ID。
        internal string CameraId { get; }

        /// <summary>记录临时机位和结束借用的回调。</summary>
        /// <param name="cameraId">临时机位 ID。</param>
        /// <param name="release">由相机管理器提供的释放函数。</param>
        internal TemporaryCameraHandle(string cameraId, Action<TemporaryCameraHandle> release)
        {
            CameraId = cameraId;
            _release = release;
        }

        /// <summary>结束本次借用，可以重复调用。</summary>
        public void Dispose()
        {
            _release?.Invoke(this);
        }

        /// <summary>清掉回调，后续调用不会影响新的借用。</summary>
        internal void Detach()
        {
            _release = null;
        }
    }

    /// <summary>记录一次 Timeline 播放，可以主动停止并接收收尾通知。</summary>
    public sealed class SequenceHandle
    {
        private Action<SequenceHandle> _stop;

        // 本次演出使用的 Unity 播放组件。
        internal PlayableDirector Director { get; private set; }

        // 相机管理器完成收尾后才会变为 true。
        public bool IsDone { get; private set; }

        // 收尾完成后触发一次。晚于触发时订阅的调用方可读 IsDone。
        public event Action<SequenceHandle> Ended;

        /// <summary>记录要播放的 Director 和停止回调。</summary>
        /// <param name="director">由调用方配置好的播放组件。</param>
        /// <param name="stop">由相机管理器提供的停止函数。</param>
        internal SequenceHandle(PlayableDirector director, Action<SequenceHandle> stop)
        {
            Director = director;
            _stop = stop;
        }

        /// <summary>提前停止这一次演出，并由相机管理器收尾。</summary>
        public void Stop()
        {
            _stop?.Invoke(this);
        }

        /// <summary>清掉本次播放引用并发出结束通知。</summary>
        internal void Complete()
        {
            IsDone = true;
            Director = null;
            _stop = null;

            // 先清掉订阅，再通知等待这次演出的调用方。
            var ended = Ended;
            Ended = null;
            ended?.Invoke(this);
        }
    }
}
