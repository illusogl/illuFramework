using System;
using System.Collections.Generic;
using ManagerOfManagers.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Playables;

namespace Illu.Camera
{
    /// <summary>管理场景机位、临时切镜和一次性 Timeline 演出。</summary>
    public sealed class CameraManager : Singleton<CameraManager>
    {
        // 同一个场景的机位都从这里按 ID 查找。
        private readonly Dictionary<string, CinemachineVirtualCameraBase> _cameras = new(StringComparer.Ordinal);

        // 当前场景绑定只持有一套机位。句柄用于识别请求是否属于本次绑定。
        private CameraRig _rig;
        private RigBinding _binding;
        private TemporaryCameraHandle _temporaryCamera;
        private SequenceHandle _sequence;
        // 一次只抬高一个机位，保存该机位原本的优先级设置。
        private CinemachineVirtualCameraBase _promotedCamera;
        private PrioritySettings _originalPriority;
        private bool _initialized;
        // Unity 发出停止通知后，还需要退出播放图才能交还镜头。
        private int _sequenceStoppedFrame = -1;

        // 常用机位的选择可以在临时镜头或 Timeline 生效时更新。
        private string _gameplayCameraId;

        // 相机模块在 Core 初始化后可用，具体绑定由场景入口发起。
        public override int Order => 25;

        // 当前选中的常用机位。未绑定相机组时为 null。
        public string CurrentGameplayCameraId => _gameplayCameraId;

        // 从提交播放到完成收尾期间都保持 true。
        public bool IsSequencePlaying => _sequence != null;

        /// <summary>由框架创建纯 C# 相机管理器。</summary>
        private CameraManager()
        {
        }

        /// <summary>允许场景入口开始绑定相机组。</summary>
        public override void OnInit()
        {
            _initialized = true;
        }

        /// <summary>注册一套相机组并选中默认机位。</summary>
        /// <param name="rig">场景中配置好的相机组。</param>
        /// <returns>成功时返回本次绑定句柄，初始化未完成、已有绑定或配置有误时返回 null。</returns>
        public RigBinding BindRig(CameraRig rig)
        {
            if (!_initialized || !IsActive || _binding != null || !IsRigAvailable(rig))
                return null;

            foreach (var entry in rig.Cameras)
            {
                if (string.IsNullOrWhiteSpace(entry.Id) || !IsCameraForBrain(entry.Camera, rig.Brain)
                    || !_cameras.TryAdd(entry.Id, entry.Camera))
                {
                    _cameras.Clear();
                    return null;
                }
            }

            if (string.IsNullOrWhiteSpace(rig.DefaultCameraId)
                || !_cameras.TryGetValue(rig.DefaultCameraId, out var defaultCamera)
                || !defaultCamera.isActiveAndEnabled)
            {
                _cameras.Clear();
                return null;
            }

            // 配置全部通过后再建立绑定，避免只登记了一半机位。
            _rig = rig;
            _binding = new RigBinding(ReleaseRig);
            _rig.Disabled += OnRigDisabled;
            _gameplayCameraId = rig.DefaultCameraId;
            SetPreferredCamera(defaultCamera);
            return _binding;
        }

        /// <summary>修改当前的常用机位，实际过渡由 Cinemachine Brain 处理。</summary>
        /// <param name="cameraId">已注册的机位 ID。</param>
        /// <returns>接受选择时返回 true，机位不可用或相机组未就绪时返回 false。</returns>
        public bool SwitchTo(string cameraId)
        {
            if (!IsActive || !TryGetCamera(cameraId, out _))
                return false;

            _gameplayCameraId = cameraId;
            ApplyCameraSelection();
            return true;
        }

        /// <summary>借用一个临时机位，直到调用方释放句柄。</summary>
        /// <param name="cameraId">用于暂时接管画面的机位 ID。</param>
        /// <returns>成功时返回临时机位句柄，已有借用或机位不可用时返回 null。</returns>
        public TemporaryCameraHandle UseTemporaryCamera(string cameraId)
        {
            if (!IsActive || _temporaryCamera != null || !TryGetCamera(cameraId, out var camera))
                return null;

            _temporaryCamera = new TemporaryCameraHandle(cameraId, ReleaseTemporaryCamera);
            SetPreferredCamera(camera);
            return _temporaryCamera;
        }

        /// <summary>从头播放一次已配置的 Timeline，并管理它的停止和收尾。</summary>
        /// <param name="director">轨道和引用已配置、播放后不保留尾帧的 Director。</param>
        /// <returns>成功提交时返回本次播放句柄，未绑定、已有演出或 Director 不可用时返回 null。</returns>
        public SequenceHandle PlayTimeline(PlayableDirector director)
        {
            if (!IsActive || !IsRigAvailable(_rig) || _sequence != null
                || director == null || !director.isActiveAndEnabled || director.playableAsset == null
                || director.extrapolationMode != DirectorWrapMode.None
                || director.state == PlayState.Playing || director.playableGraph.IsValid())
                return null;

            // 先登记本次播放，再启动 Director。自然结束和外部停止都能收到通知。
            var sequence = new SequenceHandle(director, StopSequence);
            _sequence = sequence;
            _sequenceStoppedFrame = -1;
            director.stopped += OnDirectorStopped;

            try
            {
                director.time = 0;
                director.Play();
                return sequence;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                RequestSequenceStop();
                return null;
            }
        }

        /// <summary>完成已退出的演出，并清理已失效的相机引用。</summary>
        /// <param name="dt">框架传入的帧间隔，本模块通过 Unity 的状态判断收尾时机。</param>
        public override void OnTick(float dt)
        {
            if (_binding != null)
            {
                if (!IsRigAvailable(_rig))
                    _binding.Dispose();
                else if (IsActive)
                    ApplyCameraSelection();
            }

            // 即使暂停接收请求或已解绑，也继续等 Unity 退出旧的播放图。
            if (_sequence == null)
                return;

            var director = _sequence.Director;
            if (director == null || !director.isActiveAndEnabled)
                RequestSequenceStop();
            else if (!director.playableGraph.IsValid() && director.state != PlayState.Playing)
                RecordSequenceStop();

            if (_sequenceStoppedFrame >= 0 && Time.frameCount != _sequenceStoppedFrame
                && (director == null || !director.playableGraph.IsValid()))
                FinishSequence();
        }

        /// <summary>由 Hub 停止相机模块并归还场景引用。</summary>
        public override void OnDispose()
        {
            _initialized = false;
            _binding?.Dispose();
            RequestSequenceStop();
            FinishSequence();
        }

        /// <summary>确认相机组和输出 Brain 都仍可用。</summary>
        /// <param name="rig">要检查的相机组。</param>
        /// <returns>相机组和 Brain 都有效且启用时返回 true。</returns>
        private static bool IsRigAvailable(CameraRig rig)
        {
            return rig != null && rig.isActiveAndEnabled && rig.Brain != null && rig.Brain.isActiveAndEnabled;
        }

        /// <summary>确认机位能由指定 Brain 直接选择。</summary>
        /// <param name="camera">要检查的虚拟相机。</param>
        /// <param name="brain">该组镜头的输出 Brain。</param>
        /// <returns>机位存在、属于顶层且输出通道匹配时返回 true。</returns>
        private static bool IsCameraForBrain(CinemachineVirtualCameraBase camera, CinemachineBrain brain)
        {
            return camera != null && camera.ParentCamera == null && brain.IsValidChannel(camera);
        }

        /// <summary>查找一个当前可以切过去的机位。</summary>
        /// <param name="cameraId">要查找的机位 ID。</param>
        /// <param name="camera">找到的机位，失败时为 null。</param>
        /// <returns>找到且当前可用时返回 true。</returns>
        private bool TryGetCamera(string cameraId, out CinemachineVirtualCameraBase camera)
        {
            camera = null;
            if (string.IsNullOrWhiteSpace(cameraId) || !IsRigAvailable(_rig)
                || !_cameras.TryGetValue(cameraId, out var candidate)
                || !IsCameraForBrain(candidate, _rig.Brain) || !candidate.isActiveAndEnabled)
                return false;

            camera = candidate;
            return true;
        }

        /// <summary>决定 Brain 应该使用哪个机位，作为 Timeline 交还控制后的画面。</summary>
        private void ApplyCameraSelection()
        {
            if (_temporaryCamera != null && TryGetCamera(_temporaryCamera.CameraId, out var temporary))
            {
                SetPreferredCamera(temporary);
                return;
            }

            if (_temporaryCamera != null)
            {
                // 临时机位被停用或销毁后，旧借用自动结束。
                _temporaryCamera.Detach();
                _temporaryCamera = null;
            }

            if (!TryGetCamera(_gameplayCameraId, out var gameplay))
            {
                _gameplayCameraId = TryGetCamera(_rig.DefaultCameraId, out gameplay)
                    ? _rig.DefaultCameraId
                    : null;
            }

            SetPreferredCamera(gameplay);
        }

        /// <summary>让指定机位排在 Brain 的候选队列前面。</summary>
        /// <param name="camera">当前首选机位，为 null 时只归还之前的机位。</param>
        private void SetPreferredCamera(CinemachineVirtualCameraBase camera)
        {
            if (camera != null && camera == _promotedCamera)
                return;

            RestorePromotedCamera();
            if (camera == null)
                return;

            // 一次只提高一台机位的优先级，切走时还原 Inspector 中原有的完整配置。
            _promotedCamera = camera;
            _originalPriority = camera.Priority;
            camera.Priority.Value = int.MaxValue;
            camera.Prioritize();
        }

        /// <summary>把之前提升过的机位优先级恢复到绑定前的值。</summary>
        private void RestorePromotedCamera()
        {
            var camera = _promotedCamera;
            _promotedCamera = null;
            if (camera != null)
            {
                camera.Priority = _originalPriority;
                if (camera.isActiveAndEnabled)
                    camera.Prioritize();
            }
        }

        /// <summary>结束本次临时借用，并根据最新选择恢复镜头。</summary>
        /// <param name="handle">请求释放的句柄。</param>
        private void ReleaseTemporaryCamera(TemporaryCameraHandle handle)
        {
            if (_temporaryCamera != handle)
                return;

            handle.Detach();
            _temporaryCamera = null;
            if (IsRigAvailable(_rig))
                ApplyCameraSelection();
        }

        /// <summary>相机组停用时释放当前绑定。</summary>
        private void OnRigDisabled()
        {
            _binding?.Dispose();
        }

        /// <summary>解除场景绑定，清理机位、临时镜头和在播演出。</summary>
        /// <param name="binding">请求解除的场景绑定。</param>
        private void ReleaseRig(RigBinding binding)
        {
            if (_binding != binding)
                return;

            if (!ReferenceEquals(_rig, null))
                _rig.Disabled -= OnRigDisabled;

            // 先清掉场景状态。演出结束回调发生时，访问旧机位的请求会被拒绝。
            _rig = null;
            _binding = null;
            binding.Detach();
            _temporaryCamera?.Detach();
            _temporaryCamera = null;
            _gameplayCameraId = null;
            _cameras.Clear();
            RestorePromotedCamera();
            RequestSequenceStop();
        }

        /// <summary>收到 Director 已停止的通知。</summary>
        /// <param name="director">发出停止通知的 Director。</param>
        private void OnDirectorStopped(PlayableDirector director)
        {
            if (_sequence?.Director == director)
                RecordSequenceStop();
        }

        /// <summary>记录本次停止发生在哪一帧，避免提前通知调用方。</summary>
        private void RecordSequenceStop()
        {
            if (_sequenceStoppedFrame < 0)
                _sequenceStoppedFrame = Time.frameCount;
        }

        /// <summary>提前停止指定的演出。</summary>
        /// <param name="handle">要停止的那一次播放。</param>
        private void StopSequence(SequenceHandle handle)
        {
            if (_sequence == handle)
                RequestSequenceStop();
        }

        /// <summary>请求 Unity 停止当前播放，等待播放图退出。</summary>
        private void RequestSequenceStop()
        {
            if (_sequence == null || _sequenceStoppedFrame >= 0)
                return;

            // 先标记停止，避免 Director 的 stopped 回调里再次调用 Stop。
            RecordSequenceStop();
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
            var director = sequence.Director;
            if (!ReferenceEquals(director, null))
                director.stopped -= OnDirectorStopped;

            // 释放占用后再发出通知，结束回调里可以开始下一次演出。
            _sequence = null;
            _sequenceStoppedFrame = -1;
            sequence.Complete();
        }
    }
}
