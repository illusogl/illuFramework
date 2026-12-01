using System;
using System.Collections.Generic;
using ManagerOfManagers.Core;
using UnityEngine;

namespace Illu.ObjectPool
{
    using ObjectPool = UnityEngine.Pool.ObjectPool<GameObject>;

    /// <summary>在 Unity 主线程按名字管理 GameObject 对象池。</summary>
    public sealed class ObjectPoolManager : Singleton<ObjectPoolManager>
    {
        #region 内部使用的重要属性
        /// <summary>以池名为键，保存对应的 Unity 对象池。</summary>
        private readonly Dictionary<string, ObjectPool> _pools = new Dictionary<string, ObjectPool>();
        #endregion

        #region 外部索引器
        /// <summary>让使用对象池的上层 Manager 可以在它之后初始化、在它之前释放。</summary>
        public override int Order => 6;
        #endregion

        #region 初始化相关
        /// <summary>供单例基类创建对象池管理器。</summary>
        private ObjectPoolManager()
        {
        }
        #endregion

        #region 向外部提供的函数
        /// <summary>登记一个 Unity 对象池。每个名字和每个池只能登记一次。</summary>
        /// <param name="key">借出和归还时都使用的池名。</param>
        /// <param name="pool">已经配置好回调的对象池。</param>
        public void RegisterPool(string key, ObjectPool pool)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("池名不能为空。", nameof(key));

            if (pool == null)
                throw new ArgumentNullException(nameof(pool));

            if (_pools.ContainsValue(pool))
                throw new ArgumentException("这个对象池已经登记。", nameof(pool));

            // 让字典检查重复的名字，保留先登记的池。
            _pools.Add(key, pool);
        }

        /// <summary>从指定的池借出实例。池空时由 Unity 调用创建回调。</summary>
        /// <param name="key">已经登记的池名。</param>
        /// <returns>本次借出的实例。</returns>
        public GameObject Get(string key)
        {
            return _pools[key].Get();
        }

        /// <summary>把实例归还到借出时使用的池。</summary>
        /// <param name="key">借出实例时使用的池名。</param>
        /// <param name="instance">从该池借出、仍然有效且尚未归还的实例。</param>
        public void Release(string key, GameObject instance)
        {
            if (instance == null)
                throw new ArgumentNullException(nameof(instance));

            _pools[key].Release(instance);
        }

        /// <summary>在所有实例归还后移除一个池，并清理池中的闲置实例。</summary>
        /// <param name="key">要移除的池名。</param>
        /// <returns>成功移除时为 true。池不存在或有实例在用时为 false。</returns>
        public bool RemovePool(string key)
        {
            if (!_pools.TryGetValue(key, out ObjectPool pool) || pool.CountActive != 0)
                return false;

            // 先移除记录，再执行销毁回调。移除后这个名字可以重新登记。
            _pools.Remove(key);
            pool.Clear();
            return true;
        }
        #endregion

        #region Manager 生命周期
        /// <summary>随 Hub 退出清理各池中的闲置实例，并清空登记表。</summary>
        public override void OnDispose()
        {
            foreach (ObjectPool pool in _pools.Values)
            {
                try
                {
                    pool.Clear();
                }
                catch (Exception exception)
                {
                    // 一个池的销毁回调报错后，继续清理其他池。
                    Debug.LogException(exception);
                }
            }

            _pools.Clear();
        }
        #endregion
    }
}
