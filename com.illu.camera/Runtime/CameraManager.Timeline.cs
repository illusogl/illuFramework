using System;
using Illu.EventBus;
using UnityEngine;
using UnityEngine.Playables;

namespace Illu.Camera
{
    // CameraManager 中和 Director 有关的部分集中在这里，方便顺着播放、停止、收尾读。
    public sealed partial class CameraManager
    {
        #region 演出状态
        /// <summary>当前由 Manager 照管的演出。播放刚停止时还会保留，等 Unity 交还镜头才清空。</summary>
        private SequenceHandle _sequence;

        /// <summary>把 Director 的停止回调交给 EventBus 派发。</summary>
        private readonly EventTopic<PlayableDirector> _directorStopped = new();

        /// <summary>
        /// 哪一帧收到或发出了停止请求。-1 表示本次演出还没有停止。
        /// Unity 需要时间清掉内部的播放对象，Manager 会等到后续帧再检查是否已经交还镜头。
        /// </summary>
        private int _sequenceStoppedFrame = -1;

        /// <summary>告诉调用方 Manager 是否还在照管这段演出，包含等待镜头交还的时间。</summary>
        /// <value>本次演出还在播放或收尾时为 true。</value>
        public bool IsSequencePlaying => _sequence != null;
        #endregion

        #region 演出播放与收尾
        /// <summary>从头播放一次已配置的 Timeline，并管理它的停止和收尾。</summary>
        /// <param name="director">轨道和引用已配置、播放后不保留尾帧的 Director。</param>
        /// <returns>成功提交时返回本次播放句柄，未绑定、已有演出或 Director 不可用时返回 null。</returns>
        public SequenceHandle PlayTimeline(PlayableDirector director)
        {
            // 先看 Manager 能不能接演出，再看传来的 Director 能不能用。
            if (_sequence != null || !CanUseCurrentRig())
                return null;

            // Wrap Mode 为 None 时，播到末尾会交还镜头。有播放图的 Director 可能还在暂停中。
            if (director == null || !director.isActiveAndEnabled || director.playableAsset == null
                || director.extrapolationMode != DirectorWrapMode.None
                || director.state == PlayState.Playing || director.playableGraph.IsValid())
                return null;

            // 先登记本次播放，再启动 Director。自然结束和外部停止都能收到通知。
            var sequence = new SequenceHandle(director, StopSequence);
            _sequence = sequence;
            _sequenceStoppedFrame = -1;
            EventBusManager.Instance.Subscribe(_directorStopped, OnDirectorStopped);
            director.stopped += PublishDirectorStopped;

            try
            {
                // 每次都从头播，重复触发演出也从第一个镜头开始。
                director.time = 0;
                director.Play();
                return sequence;
            }
            catch (Exception error)
            {
                // 启动报错时，已经登记的句柄和订阅也需要走收尾。
                Debug.LogException(error);
                RequestSequenceStop();
                return null;
            }
        }

        /// <summary>确认 Unity 已经交还镜头，再完成当前演出的收尾。</summary>
        private void UpdateTimeline()
        {
            // 即使暂停接收请求或已解绑，也继续等 Unity 退出旧的播放图。
            if (_sequence == null)
                return;

            var director = _sequence.Director;
            if (_sequenceStoppedFrame < 0)
            {
                // 还没收到停止通知时，检查 Director 是否已经关掉、销毁或结束播放。
                if (director == null || !director.isActiveAndEnabled)
                    RequestSequenceStop();
                else if (!director.playableGraph.IsValid() && director.state != PlayState.Playing)
                    RecordSequenceStop();

                return;
            }

            // 收到停止通知后等后续帧。Unity 清掉播放图，或 Director 已销毁，才能完成收尾。
            if (Time.frameCount != _sequenceStoppedFrame && (director == null || !director.playableGraph.IsValid()))
                FinishSequence();
        }

        /// <summary>把 Unity 的停止回调发布到演出主题。</summary>
        /// <param name="director">刚停止的 Director。</param>
        private void PublishDirectorStopped(PlayableDirector director)
        {
            EventBusManager.Instance.Publish(_directorStopped, director);
        }

        /// <summary>收到 Director 已停止的通知。</summary>
        /// <param name="director">发出停止通知的 Director。</param>
        private void OnDirectorStopped(PlayableDirector director)
        {
            // 只认当前这段演出的 Director。这里记停止时间，真正的收尾留给 OnTick。
            if (_sequence?.Director == director)
                RecordSequenceStop();
        }

        /// <summary>记录本次停止发生在哪一帧，避免提前通知调用方。</summary>
        private void RecordSequenceStop()
        {
            // Stop 请求和 stopped 通知可能都来一遍。保留第一次停止所在的帧。
            if (_sequenceStoppedFrame < 0)
                _sequenceStoppedFrame = Time.frameCount;
        }

        /// <summary>提前停止指定的演出。</summary>
        /// <param name="handle">要停止的那一次播放。</param>
        private void StopSequence(SequenceHandle handle)
        {
            // 前一段演出的跳过按钮即使晚点触发，也只能停止它自己的演出。
            if (_sequence == handle)
                RequestSequenceStop();
        }

        /// <summary>请求 Unity 停止当前播放，等待播放图退出。</summary>
        private void RequestSequenceStop()
        {
            if (_sequence == null || _sequenceStoppedFrame >= 0)
                return;

            // 已确认这是第一次停止，直接记下当前帧。随后触发的 stopped 不会覆盖它。
            _sequenceStoppedFrame = Time.frameCount;
            var director = _sequence.Director;
            if (director != null && director.playableGraph.IsValid())
                director.Stop();
        }

        /// <summary>移除订阅并通知调用方本次演出已结束。</summary>
        private void FinishSequence()
        {
            if (_sequence == null)
                return;

            var sequence = _sequence;
            // 播放时才订阅，当前句柄直到 Complete 都持有 Director，可以直接解除订阅。
            sequence.Director.stopped -= PublishDirectorStopped;
            EventBusManager.Instance.Unsubscribe(_directorStopped, OnDirectorStopped);

            // 释放占用后再发出通知，结束回调里可以开始下一次演出。
            _sequence = null;
            _sequenceStoppedFrame = -1;
            sequence.Complete();
        }
        #endregion
    }
}
