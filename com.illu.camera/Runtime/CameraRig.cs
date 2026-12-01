using System;
using System.Collections.Generic;
using Illu.EventBus;
using Unity.Cinemachine;
using UnityEngine;

namespace Illu.Camera
{
    /// <summary>
    /// 在场景里把输出相机、默认机位和可切换机位配在一起，方便一次交给 Manager。
    /// 场景卸载时，这个组件会通知 Manager 把本场景的引用清掉。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Illu/相机组 (Camera Rig)")]
    public sealed class CameraRig : MonoBehaviour
    {
        /// <summary>Inspector 机位列表中的一项，配对一个机位 ID 和一台虚拟相机。</summary>
        [Serializable]
        internal struct CameraEntry
        {
            /// <summary>业务脚本切镜时传入的 ID，例如 wide。同一相机组里每个 ID 只填一次。</summary>
            [SerializeField, InspectorName("机位 ID"), Tooltip("切镜时使用的机位名称，同一相机组内不能重复。")]
            private string _id;

            /// <summary>这项对应的机位。可以拖普通虚拟相机，也可以拖 Clear Shot 这一类顶层机位。</summary>
            [SerializeField, InspectorName("虚拟相机"), Tooltip("拖入由此相机组控制的顶层 Cinemachine 虚拟相机。")]
            private CinemachineVirtualCameraBase _camera;

            /// <summary>Manager 建立机位表时，用这个 ID 当字典的键。</summary>
            internal string Id => _id;

            /// <summary>Manager 建立机位表时，把这台虚拟相机存成该 ID 对应的值。</summary>
            internal CinemachineVirtualCameraBase Camera => _camera;
        }

        /// <summary>场景里的 Cinemachine Brain。它挂在实际输出画面的相机上，负责选机位和做过渡。</summary>
        [SerializeField, InspectorName("相机控制器"), Tooltip("拖入主相机上负责输出画面的 Cinemachine Brain。")]
        private CinemachineBrain _brain;

        /// <summary>相机组刚绑定时用这个机位。平时选择的机位失效时，也会先试着回到它。</summary>
        [SerializeField, InspectorName("默认机位 ID"), Tooltip("相机组绑定后首先使用的机位，必须填写列表中已有的 ID。")]
        private string _defaultCameraId;

        /// <summary>在 Inspector 中配置的机位列表。绑定时 Manager 按 ID 建表，选中机位时再检查能否出画。</summary>
        [SerializeField, InspectorName("机位列表"), Tooltip("填写机位 ID，并拖入对应的 Cinemachine 虚拟相机。")]
        private CameraEntry[] _cameras = Array.Empty<CameraEntry>();

        /// <summary>供 Manager 读取当前相机组的 Brain，并检查机位输出通道是否匹配。</summary>
        internal CinemachineBrain Brain => _brain;

        /// <summary>供 Manager 查找开场机位，以及当前常用机位失效时的备用机位。</summary>
        internal string DefaultCameraId => _defaultCameraId;

        /// <summary>让 Manager 逐项读取 Inspector 配置。在绑定过程中只读这个列表。</summary>
        internal IReadOnlyList<CameraEntry> Cameras => _cameras;

        /// <summary>相机组被停用时发出的通知。场景卸载也会触发，Manager 用它来解绑。</summary>
        internal EventTopic<CameraRig> Disabled { get; } = new();

        /// <summary>通知管理器清理当前相机组的引用。</summary>
        private void OnDisable()
        {
            // 让 Manager 统一恢复相机优先级、停止演出和清掉场景引用。
            EventBusManager.Instance.Publish(Disabled, this);
        }
    }
}
