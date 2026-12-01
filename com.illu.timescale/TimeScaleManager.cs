using System;
using ManagerOfManagers.Core;
using UnityEngine;

namespace Illu.TimeScale
{
    /// <summary>
    /// 管理游戏的时间倍率，供菜单暂停和恢复游戏。
    /// </summary>
    public class TimeScaleManager : Singleton<TimeScaleManager>
    {
        #region 内部参数
        /// <summary>
        /// 游戏恢复时要使用的时间倍率。
        /// </summary>
        private float _resumeScale;
        #endregion

        #region 外部索引器
        /// <summary>
        /// Unity 当前使用的时间倍率。
        /// </summary>
        public float NowTimeScale => Time.timeScale;

        /// <summary>
        /// 为 true 时，游戏正处于本管理器触发的暂停中。
        /// </summary>
        public bool IsPaused { get; private set; }

        /// <summary>
        /// 本管理器在 Hub 中的调度顺序。
        /// </summary>
        public override int Order => 4;
        #endregion

        #region 外部调用方法
        /// <summary>
        /// 暂停游戏，记下恢复时要使用的倍率。
        /// </summary>
        public void Pause()
        {
            if (IsPaused) return;

            // 只在第一次暂停时记录倍率，避免用暂停中的 0 覆盖它。
            _resumeScale = Time.timeScale;
            Time.timeScale = 0f;
            IsPaused = true;
        }

        /// <summary>
        /// 结束暂停，恢复游戏的时间倍率。
        /// </summary>
        public void Resume()
        {
            if (!IsPaused) return;

            Time.timeScale = _resumeScale;
            IsPaused = false;
        }

        /// <summary>
        /// 设置游戏的运行倍率。暂停时，等游戏恢复后再应用。
        /// </summary>
        /// <param name="newTime">新的时间倍率，必须为有限正数。</param>
        public void SetTimeScale(float newTime)
        {
            if (newTime <= 0f || float.IsNaN(newTime) || float.IsInfinity(newTime))
                throw new ArgumentOutOfRangeException(nameof(newTime), newTime, "时间倍率必须为有限正数。");

            if (IsPaused)
                _resumeScale = newTime;
            else
                Time.timeScale = newTime;
        }
        #endregion

        #region Manager 生命周期
        /// <summary>
        /// 释放管理器时结束仍在进行的暂停。
        /// </summary>
        public override void OnDispose()
        {
            Resume();
        }
        #endregion
    }
}
