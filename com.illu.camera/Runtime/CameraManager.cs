using System;
using System.Collections.Generic;
using Illu.EventBus;
using ManagerOfManagers.Core;
using Unity.Cinemachine;

namespace Illu.Camera
{
    /// <summary>管理场景机位、临时切镜和一次性 Timeline 演出。</summary>
    public sealed partial class CameraManager : Singleton<CameraManager>
    {
        #region 状态情况
        /// <summary>
        /// 当前场景的机位表。收到 "wide" 这样的 ID 时，就从这里找到对应的虚拟相机。
        /// ID 按原样比较，空格和大小写都算在内。相机组解绑时清空整张表。
        /// </summary>
        private readonly Dictionary<string, CinemachineVirtualCameraBase> _cameras = new(StringComparer.Ordinal);

        /// <summary>当前绑定的场景相机组，里面有输出画面的 Brain 和默认机位。解绑后为空。</summary>
        private CameraRig _rig;

        /// <summary>这次绑定的归还凭据。只有拿着这一份凭据，才能解除当前绑定。</summary>
        private RigBinding _binding;

        /// <summary>当前借出的临时镜头。它保存借用的机位 ID，归还后再选回常用机位。</summary>
        private TemporaryCameraHandle _temporaryCamera;

        /// <summary>当前被提高优先级的虚拟相机。换机位或解绑时，要把它的优先级还回去。</summary>
        private CinemachineVirtualCameraBase _promotedCamera;

        /// <summary>提高优先级前保存的整份设置，包含启用开关和数值。只在恢复 _promotedCamera 时使用。</summary>
        private PrioritySettings _originalPriority;

        /// <summary>Hub 是否已调用 OnInit。绑定场景相机组前要等它就绪。</summary>
        private bool _initialized;

        /// <summary>
        /// 平时应该用的机位 ID。借着临时镜头或播放演出时也能更新，画面交还后就用最新选择。
        /// 当前没有可用的常用机位时为空。
        /// </summary>
        private string _gameplayCameraId;

        /// <summary>读取平时选中的机位 ID。临时特写或演出接管画面时，它仍然表示平时的选择。</summary>
        /// <value>常用机位的 ID。相机组未绑定或当前没有可用的常用机位时为 null。</value>
        public string CurrentGameplayCameraId => _gameplayCameraId;
        #endregion

        #region Manager 生命周期
        /// <summary>Hub 用它安排启动和释放顺序。数值小的先启动，关闭时顺序倒过来。</summary>
        public override int Order => 25;

        /// <summary>由框架创建纯 C# 相机管理器。</summary>
        private CameraManager() { }

        /// <summary>允许场景入口开始绑定相机组。</summary>
        public override void OnInit()
        {
            _initialized = true;
        }

        /// <summary>每帧先检查场景机位，再处理 Timeline 是否已经结束。</summary>
        /// <param name="dt">框架传入的帧间隔，本模块通过 Unity 的状态判断收尾时机。</param>
        public override void OnTick(float dt)
        {
            if (_binding != null)
            {
                // 相机组或 Brain 有可能已被关掉。每帧兜底检查，及时清掉失效的引用。
                if (!IsRigAvailable(_rig))
                    _binding.Dispose();
                else if (IsActive)
                    ApplyCameraSelection();
            }

            UpdateTimeline();
        }

        /// <summary>由 Hub 停止相机模块并归还场景引用。</summary>
        public override void OnDispose()
        {
            _initialized = false;
            _binding?.Dispose();
            RequestSequenceStop();
            // Hub 正在关闭，之后不会再驱动 OnTick，这里把播放引用和事件一起清掉。
            FinishSequence();
        }
        #endregion

        #region 场景绑定
        /// <summary>注册一套相机组并选中默认机位。</summary>
        /// <param name="rig">场景中配置好的相机组。</param>
        /// <returns>成功时返回本次绑定句柄，初始化未完成、已有绑定或配置有误时返回 null。</returns>
        public RigBinding BindRig(CameraRig rig)
        {
            // 先确认 Hub 已启动、Manager 可以接请求，而且现在只有一套相机组要管。
            if (!_initialized || !IsActive || _binding != null || !IsRigAvailable(rig))
                return null;

            foreach (var entry in rig.Cameras)
            {
                // 同一个 ID 只能登记一台相机，重复时撤回本次登记。
                if (!_cameras.TryAdd(entry.Id ?? string.Empty, entry.Camera))
                {
                    _cameras.Clear();
                    return null;
                }
            }

            // 一绑定就要有画面，所以默认机位必须能查到，而且当前能出画。
            var defaultCamera = FindUsableCamera(rig.DefaultCameraId, rig);
            if (defaultCamera == null)
            {
                _cameras.Clear();
                return null;
            }

            // 机位表建好、默认机位可以用之后，再正式绑定这一组相机。
            _rig = rig;
            _binding = new RigBinding(ReleaseRig);
            // 场景被卸载或相机组被关掉时，也要走同一套解绑逻辑。
            EventBusManager.Instance.Subscribe(_rig.Disabled, OnRigDisabled);
            _gameplayCameraId = rig.DefaultCameraId;
            SetPreferredCamera(defaultCamera);
            return _binding;
        }

        /// <summary>相机组停用时释放当前绑定。</summary>
        /// <param name="rig">发出停用通知的相机组。</param>
        private void OnRigDisabled(CameraRig rig)
        {
            // 绑定成功才订阅 Disabled，解绑时先取消订阅。
            if (_rig == rig)
                _binding?.Dispose();
        }

        /// <summary>解除场景绑定，清理机位、临时镜头和在播演出。</summary>
        /// <param name="binding">请求解除的场景绑定。</param>
        private void ReleaseRig(RigBinding binding)
        {
            // 旧场景的句柄可能晚一拍才释放，先确认它属于当前这次绑定。
            if (_binding != binding)
                return;

            // 只要本次绑定还在，Manager 就还持有相机组的 C# 引用，可以解除订阅。
            EventBusManager.Instance.Unsubscribe(_rig.Disabled, OnRigDisabled);

            // 先清掉场景状态。演出结束回调发生时，访问旧机位的请求会被拒绝。
            _rig = null;
            _binding = null;
            binding.Detach();
            _temporaryCamera?.Detach();
            _temporaryCamera = null;
            _gameplayCameraId = null;
            _cameras.Clear();
            // 把原优先级还给相机，再停止场景里还没播完的演出。
            RestorePromotedCamera();
            RequestSequenceStop();
        }

        /// <summary>检查当前相机组能否接收新的切镜或播放请求。</summary>
        /// <returns>Manager 已启用，且相机组和 Brain 仍可用时返回 true。</returns>
        private bool CanUseCurrentRig()
        {
            return IsActive && IsRigAvailable(_rig);
        }

        /// <summary>确认相机组和输出 Brain 都仍可用。</summary>
        /// <param name="rig">要检查的相机组。</param>
        /// <returns>相机组和 Brain 都有效且启用时返回 true。</returns>
        private static bool IsRigAvailable(CameraRig rig)
        {
            return rig != null && rig.isActiveAndEnabled && rig.Brain != null && rig.Brain.isActiveAndEnabled;
        }
        #endregion

        #region 机位切换
        /// <summary>修改当前的常用机位，实际过渡由 Cinemachine Brain 处理。</summary>
        /// <param name="cameraId">已注册的机位 ID。</param>
        /// <returns>接受选择时返回 true，机位不可用或相机组未就绪时返回 false。</returns>
        public bool SwitchTo(string cameraId)
        {
            if (!CanUseCurrentRig() || FindUsableCamera(cameraId, _rig) == null)
                return false;

            // 先记住平时想用谁。如果还借着特写，下面会继续保留特写。
            _gameplayCameraId = cameraId;
            ApplyCameraSelection();
            return true;
        }

        /// <summary>借用一个临时机位，直到调用方释放句柄。</summary>
        /// <param name="cameraId">用于暂时接管画面的机位 ID。</param>
        /// <returns>成功时返回临时机位句柄，已有借用或机位不可用时返回 null。</returns>
        public TemporaryCameraHandle UseTemporaryCamera(string cameraId)
        {
            // 只借出一个临时镜头。已有借用时，等它归还后再借下一台。
            if (_temporaryCamera != null || !CanUseCurrentRig())
                return null;

            var camera = FindUsableCamera(cameraId, _rig);
            if (camera == null)
                return null;

            // 句柄交给借用者。调用 Dispose 时会带着这一份句柄回来归还镜头。
            _temporaryCamera = new TemporaryCameraHandle(cameraId, ReleaseTemporaryCamera);
            SetPreferredCamera(camera);
            return _temporaryCamera;
        }

        /// <summary>决定 Brain 应该使用哪个机位，作为 Timeline 交还控制后的画面。</summary>
        private void ApplyCameraSelection()
        {
            // 正在借用的机位排在常用机位前面。Timeline 有镜头片段时，会暂时盖过 Brain 的选择。
            var temporary = FindUsableCamera(_temporaryCamera?.CameraId, _rig);
            if (temporary != null)
            {
                SetPreferredCamera(temporary);
                return;
            }

            // 临时机位失效后结束借用。没有借用时，这两行也可以直接通过。
            _temporaryCamera?.Detach();
            _temporaryCamera = null;

            var gameplay = FindUsableCamera(_gameplayCameraId, _rig);
            if (gameplay == null)
            {
                // 常用机位失效时尝试默认机位。两台都用不了，就交回之前提高的优先级。
                gameplay = FindUsableCamera(_rig.DefaultCameraId, _rig);
                _gameplayCameraId = gameplay == null ? null : _rig.DefaultCameraId;
            }

            SetPreferredCamera(gameplay);
        }

        /// <summary>让指定机位排在 Brain 的候选队列前面。</summary>
        /// <param name="camera">当前首选机位，为 null 时只归还之前的机位。</param>
        private void SetPreferredCamera(CinemachineVirtualCameraBase camera)
        {
            // 没有可用机位时，只把之前改过的优先级还回去。
            if (camera == null)
            {
                RestorePromotedCamera();
                return;
            }

            // 还是同一台首选机位时，沿用已有的优先级和备份。
            if (camera == _promotedCamera)
                return;

            RestorePromotedCamera();

            // 一次只提高一台机位的优先级，切走时还原 Inspector 中原有的完整配置。
            _promotedCamera = camera;
            _originalPriority = camera.Priority;
            camera.Priority.Value = int.MaxValue;
            // 刷新 Brain 的候选队列。真正切过去时，Brain 会用场景里配置好的过渡。
            camera.Prioritize();
        }

        /// <summary>把上一台机位的优先级恢复到本次提高之前的设置。</summary>
        private void RestorePromotedCamera()
        {
            // 先清掉正在管理的机位引用。即使相机已经销毁，下次也可以正常选新机位。
            var camera = _promotedCamera;
            _promotedCamera = null;
            if (camera != null)
            {
                camera.Priority = _originalPriority;
                // 相机还在启用时，让恢复后的优先级立即反映在候选队列里。
                if (camera.isActiveAndEnabled)
                    camera.Prioritize();
            }
        }

        /// <summary>结束本次临时借用，并根据最新选择恢复镜头。</summary>
        /// <param name="handle">请求释放的句柄。</param>
        private void ReleaseTemporaryCamera(TemporaryCameraHandle handle)
        {
            // 只归还这次借出的镜头，重复释放或拿旧句柄都会直接返回。
            if (_temporaryCamera != handle)
                return;

            handle.Detach();
            _temporaryCamera = null;
            // 借用期间可能已经切过常用机位。重新选一次，就能接到最新的选择。
            if (IsRigAvailable(_rig))
                ApplyCameraSelection();
        }

        /// <summary>确认机位能由指定 Brain 直接选择。</summary>
        /// <param name="camera">要检查的虚拟相机。</param>
        /// <param name="brain">该组镜头的输出 Brain。</param>
        /// <returns>机位存在、属于顶层且输出通道匹配时返回 true。</returns>
        private static bool IsCameraForBrain(CinemachineVirtualCameraBase camera, CinemachineBrain brain)
        {
            // Clear Shot 等组件会自己选子机位。这里登记父机位，并检查它的通道是否被 Brain 接收。
            return camera != null && camera.ParentCamera == null && brain.IsValidChannel(camera);
        }

        /// <summary>查找可以切过去的虚拟相机。</summary>
        /// <param name="cameraId">要查找的机位 ID。</param>
        /// <param name="rig">提供相机输出的相机组。</param>
        /// <returns>找到且能出画时返回虚拟相机，找不到或机位不能用时返回 null。</returns>
        private CinemachineVirtualCameraBase FindUsableCamera(string cameraId, CameraRig rig)
        {
            // 没填 ID 就没有机位可选。有空格的名字按原样查找。
            if (string.IsNullOrEmpty(cameraId) || !_cameras.TryGetValue(cameraId, out var camera))
                return null;

            // 只在要用这台机位时，检查它是否启用、能否交给这个 Brain 出画。
            return IsCameraForBrain(camera, rig.Brain) && camera.isActiveAndEnabled ? camera : null;
        }
        #endregion
    }
}
