using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace Illu.Camera
{
    /// <summary>把一个场景的相机输出和可切换机位交给相机管理器。</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Illu/相机组 (Camera Rig)")]
    public sealed class CameraRig : MonoBehaviour
    {
        [Serializable]
        internal struct CameraEntry
        {
            // 玩法按这个 ID 找机位，同一相机组内需要唯一。
            [SerializeField, InspectorName("机位 ID"), Tooltip("切镜时使用的机位名称，同一相机组内不能重复。")]
            private string _id;

            // 接受普通虚拟相机，也接受 Clear Shot 等管理型虚拟相机。
            [SerializeField, InspectorName("虚拟相机"), Tooltip("拖入由此相机组控制的顶层 Cinemachine 虚拟相机。")]
            private CinemachineVirtualCameraBase _camera;

            // 供管理器建立机位字典。
            internal string Id => _id;
            internal CinemachineVirtualCameraBase Camera => _camera;
        }

        // Brain 挂在实际输出画面的 Unity 相机上。
        [SerializeField, InspectorName("相机控制器"), Tooltip("拖入主相机上负责输出画面的 Cinemachine Brain。")]
        private CinemachineBrain _brain;

        // 绑定时选中这个机位，默认机位从下面的列表里按 ID 查找。
        [SerializeField, InspectorName("默认机位 ID"), Tooltip("相机组绑定后首先使用的机位，必须填写列表中已有的 ID。")]
        private string _defaultCameraId;

        // 机位使用列表在 Inspector 配置，运行时由管理器建字典。
        [SerializeField, InspectorName("机位列表"), Tooltip("填写机位 ID，并拖入对应的 Cinemachine 虚拟相机。")]
        private CameraEntry[] _cameras = Array.Empty<CameraEntry>();

        // 由管理器读取配置，不对业务暴露场景机位表。
        internal CinemachineBrain Brain => _brain;
        internal string DefaultCameraId => _defaultCameraId;
        internal IReadOnlyList<CameraEntry> Cameras => _cameras;

        // 场景对象停用或卸载时通知管理器释放绑定。
        internal event Action Disabled;

        /// <summary>通知管理器清理当前相机组的引用。</summary>
        private void OnDisable()
        {
            Disabled?.Invoke();
        }
    }
}
