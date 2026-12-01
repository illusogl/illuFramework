using System;
using Illu.EventBus;
using UnityEngine.Playables;

namespace Illu.Camera
{
    /// <summary>记录一次场景相机组绑定，可以主动释放。</summary>
    public sealed class RigBinding : IDisposable
    {
        /// <summary>解除本次场景绑定的回调。解绑后会清掉，旧句柄重复释放时就不会再有动作。</summary>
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
            // 把自己交给 Manager，它会确认这还是当前那次绑定。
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
        /// <summary>归还本次临时机位的回调。借用结束后会清掉，后来借到的镜头还能继续用。</summary>
        private Action<TemporaryCameraHandle> _release;

        /// <summary>本次借用的机位 ID。Manager 用它检查临时相机是否还可用。</summary>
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
            // 把自己交给 Manager，它会核对借用身份，再重新选择机位。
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
        /// <summary>提前结束本次演出的回调。演出收尾后会清掉，再点跳过也不会停掉下一段演出。</summary>
        private Action<SequenceHandle> _stop;

        /// <summary>本次演出专用的结束主题。</summary>
        private readonly EventTopic<SequenceHandle> _ended = new();

        /// <summary>正在驱动本次演出的 Unity 播放组件。收尾后清空，避免句柄继续持有场景对象。</summary>
        internal PlayableDirector Director { get; private set; }

        /// <summary>让调用方知道这次演出是否已经收尾。刚点 Stop 时，Unity 可能还在交还镜头。</summary>
        /// <value>Manager 清完本次播放后为 true。</value>
        public bool IsDone { get; private set; }

        /// <summary>本次演出收尾后触发一次，并把当前句柄传给订阅者。晚于通知时可以直接读 IsDone。</summary>
        public event Action<SequenceHandle> Ended
        {
            add
            {
                if (!IsDone && value != null)
                    EventBusManager.Instance.Subscribe(_ended, value);
            }
            remove
            {
                if (value != null)
                    EventBusManager.Instance.Unsubscribe(_ended, value);
            }
        }

        /// <summary>记录要播放的 Director 和停止回调。</summary>
        /// <param name="director">由调用方配置好的播放组件。</param>
        /// <param name="stop">由相机管理器提供的停止函数。</param>
        internal SequenceHandle(PlayableDirector director, Action<SequenceHandle> stop)
        {
            Director = director;
            _stop = stop;
        }

        /// <summary>请求提前停止这一次演出。需要等收尾完成时，读取 IsDone 或订阅 Ended。</summary>
        public void Stop()
        {
            // 停止的是这份句柄对应的演出。具体什么时候算结束由 Manager 确认。
            _stop?.Invoke(this);
        }

        /// <summary>清掉本次播放引用并发出结束通知。</summary>
        internal void Complete()
        {
            // 先把状态更新干净。外部收到通知后可以立即读取 IsDone，或开始下一段演出。
            IsDone = true;
            Director = null;
            _stop = null;

            // 先清掉订阅，再通知等待这次演出的调用方。
            EventBusManager.Instance.PublishOnce(_ended, this);
        }
    }
}
