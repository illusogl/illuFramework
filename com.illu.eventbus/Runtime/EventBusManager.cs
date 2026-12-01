using System;
using System.Collections.Generic;
using ManagerOfManagers.Core;

namespace Illu.EventBus
{
    /// <summary>
    /// 定义接收指定类型事件的方法。
    /// </summary>
    /// <typeparam name="TEvent">监听的事件类型。</typeparam>
    /// <param name="eventData">本次发布的事件数据。</param>
    public delegate void EventListener<TEvent>(TEvent eventData);

    /// <summary>用独立实例标记一组订阅，让同类型通知也能只发给指定的订阅者。</summary>
    /// <typeparam name="TEvent">这个主题接收的事件数据类型。</typeparam>
    public sealed class EventTopic<TEvent>
    {
        /// <summary>创建一个独立的事件主题。</summary>
        public EventTopic() { }
    }

    /// <summary>
    /// 在 Unity 主线程按事件类型管理订阅，并在发布时立即通知监听者。
    /// </summary>
    public sealed class EventBusManager : Singleton<EventBusManager>
    {
        #region 内部使用的重要属性
        /// <summary>
        /// 键是事件类型或具体的事件主题，值是对应的全部回调。
        /// </summary>
        private readonly Dictionary<object, Delegate> _listeners = new Dictionary<object, Delegate>();
        #endregion

        #region 外部索引器
        /// <summary>
        /// 让事件总线在其他框架 Manager 之后释放。
        /// </summary>
        public override int Order => 3;
        #endregion

        #region 初始化相关
        /// <summary>
        /// 供单例基类创建事件总线。
        /// </summary>
        private EventBusManager()
        {
        }
        #endregion

        #region 向外部提供的函数
        /// <summary>
        /// 为指定类型追加一次订阅。同一个回调可以订阅多次。
        /// </summary>
        /// <typeparam name="TEvent">要订阅的事件类型。</typeparam>
        /// <param name="listener">收到事件时执行的回调。</param>
        public void Subscribe<TEvent>(EventListener<TEvent> listener)
        {
            if (listener == null)
                throw new ArgumentNullException(nameof(listener));

            // 首次订阅直接存入回调，后续订阅追加到已有回调后面。
            AddListener(typeof(TEvent), listener);
        }

        /// <summary>
        /// 移除指定类型的一次订阅。找不到对应订阅时直接结束。
        /// </summary>
        /// <typeparam name="TEvent">要取消订阅的事件类型。</typeparam>
        /// <param name="listener">订阅时使用的回调。</param>
        public void Unsubscribe<TEvent>(EventListener<TEvent> listener)
        {
            if (listener == null)
                throw new ArgumentNullException(nameof(listener));

            RemoveListener(typeof(TEvent), listener);
        }

        /// <summary>
        /// 按订阅顺序通知发布开始时已登记的回调。没有订阅时直接结束。
        /// </summary>
        /// <typeparam name="TEvent">用于查找订阅的事件类型。</typeparam>
        /// <param name="eventData">传给各个回调的事件数据。</param>
        public void Publish<TEvent>(TEvent eventData)
        {
            if (_listeners.TryGetValue(typeof(TEvent), out Delegate registered))
            {
                // 回调中的订阅变更会替换字典条目，本次仍按发布开始时的回调执行。
                ((EventListener<TEvent>)registered)(eventData);
            }
        }

        /// <summary>把回调登记到指定的主题。</summary>
        /// <typeparam name="TEvent">主题接收的事件类型。</typeparam>
        /// <param name="topic">发布和订阅时共同使用的主题实例。</param>
        /// <param name="listener">收到主题通知时执行的回调。</param>
        public void Subscribe<TEvent>(EventTopic<TEvent> topic, Action<TEvent> listener)
        {
            if (listener == null)
                throw new ArgumentNullException(nameof(listener));

            AddListener(topic, listener);
        }

        /// <summary>移除指定主题下的一次订阅。</summary>
        /// <typeparam name="TEvent">主题接收的事件类型。</typeparam>
        /// <param name="topic">订阅时使用的主题实例。</param>
        /// <param name="listener">订阅时使用的回调。</param>
        public void Unsubscribe<TEvent>(EventTopic<TEvent> topic, Action<TEvent> listener)
        {
            if (listener == null)
                throw new ArgumentNullException(nameof(listener));

            RemoveListener(topic, listener);
        }

        /// <summary>按订阅顺序向指定主题发布通知。</summary>
        /// <typeparam name="TEvent">主题接收的事件类型。</typeparam>
        /// <param name="topic">要通知的主题实例。</param>
        /// <param name="eventData">传给回调的数据。</param>
        public void Publish<TEvent>(EventTopic<TEvent> topic, TEvent eventData)
        {
            if (_listeners.TryGetValue(topic, out Delegate registered))
                ((Action<TEvent>)registered)(eventData);
        }

        /// <summary>取出并清除指定主题的订阅，再用取出的回调发布一次通知。</summary>
        /// <typeparam name="TEvent">主题接收的事件类型。</typeparam>
        /// <param name="topic">完成后要清空的主题实例。</param>
        /// <param name="eventData">传给回调的数据。</param>
        public void PublishOnce<TEvent>(EventTopic<TEvent> topic, TEvent eventData)
        {
            // 先清掉订阅，回调里再发布也不会重复通知这一批订阅者。
            if (_listeners.Remove(topic, out Delegate registered))
                ((Action<TEvent>)registered)(eventData);
        }
        #endregion

        #region 字典操作
        /// <summary>把回调追加到字典条目的末尾。</summary>
        /// <param name="key">作为字典键的事件类型或事件主题。</param>
        /// <param name="listener">要追加的回调。</param>
        private void AddListener(object key, Delegate listener)
        {
            _listeners.TryGetValue(key, out Delegate registered);
            _listeners[key] = Delegate.Combine(registered, listener);
        }

        /// <summary>移除一次订阅，最后一个回调移除时删除字典条目。</summary>
        /// <param name="key">作为字典键的事件类型或事件主题。</param>
        /// <param name="listener">要移除的回调。</param>
        private void RemoveListener(object key, Delegate listener)
        {
            if (!_listeners.TryGetValue(key, out Delegate registered))
                return;

            Delegate remaining = Delegate.Remove(registered, listener);
            if (remaining == null)
                _listeners.Remove(key);
            else
                _listeners[key] = remaining;
        }
        #endregion

        #region Manager 生命周期
        /// <summary>
        /// 随 Hub 退出清空全部订阅，释放字典对回调的引用。
        /// </summary>
        public override void OnDispose()
        {
            _listeners.Clear();
        }
        #endregion
    }
}
