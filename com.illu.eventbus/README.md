# EventBus

`EventBusManager` 用一个 `Dictionary<object, Delegate>` 管理所有订阅。全局通知以事件类型为键。只让指定实例接收的通知，以该实例持有的 `EventTopic<TEvent>` 为键。每个键的值保存对应的回调。

## 接入

先安装 Core，再安装本包。在游戏的 `GameHub.RegisterManagers()` 里调用 `Register(EventBusManager.Instance)`。如果调用方使用了自己的 asmdef，加上对 `Illu.EventBus` 的引用。

下面的 HUD 在启用时订阅，在停用时取消订阅。角色的生命值变化后，可在 Unity 主线程调用 `EventBusManager.Instance.Publish(new HealthChanged(currentHealth))`。

```csharp
using Illu.EventBus;
using UnityEngine;

public readonly struct HealthChanged
{
    public int Current { get; }

    /// <summary>记录变更后的生命值。</summary>
    /// <param name="current">角色当前的生命值。</param>
    public HealthChanged(int current)
    {
        Current = current;
    }
}

public sealed class HealthHud : MonoBehaviour
{
    /// <summary>启用时订阅生命值变化。</summary>
    private void OnEnable() => EventBusManager.Instance.Subscribe<HealthChanged>(ShowHealth);

    /// <summary>停用时取消生命值订阅。</summary>
    private void OnDisable() => EventBusManager.Instance.Unsubscribe<HealthChanged>(ShowHealth);

    /// <summary>接收变更后的生命值。</summary>
    /// <param name="change">包含当前生命值的事件。</param>
    private void ShowHealth(HealthChanged change) => Debug.Log(change.Current);
}
```

## 类图

```mermaid
classDiagram
    class Singleton~T~
    class EventBusManager {
        -Dictionary _listeners
        +int Order
        -EventBusManager()
        +Subscribe~TEvent~(EventListener listener) void
        +Unsubscribe~TEvent~(EventListener listener) void
        +Publish~TEvent~(TEvent eventData) void
        +Subscribe(topic, listener) void
        +Unsubscribe(topic, listener) void
        +Publish(topic, eventData) void
        +PublishOnce(topic, eventData) void
        +OnDispose() void
    }
    class EventListener~TEvent~ {
        <<delegate>>
    }
    class EventTopic~TEvent~ {
        +EventTopic()
    }
    Singleton <|-- EventBusManager
    EventBusManager ..> EventListener : 保存并调用回调
    EventBusManager ..> EventTopic : 用主题实例查找回调
```

## 调用规则

| 所属类型 | 访问级别 | 签名 | 行为 |
| --- | --- | --- | --- |
| `EventBusManager` | public | `void Subscribe<TEvent>(EventListener<TEvent> listener)` | 根据事件类型查找已有回调，将本次订阅追加在末尾。重复订阅会在一次发布中执行多次。 |
| `EventBusManager` | public | `void Unsubscribe<TEvent>(EventListener<TEvent> listener)` | 移除最后一次匹配的订阅。取消最后一条订阅后，删除对应的字典条目。 |
| `EventBusManager` | public | `void Publish<TEvent>(TEvent eventData)` | 从字典取出该类型的回调，按订阅顺序同步执行。没有订阅时直接结束。 |
| `EventTopic<TEvent>` | public | `EventTopic()` | 创建独立主题，供发布者与订阅者共用。 |
| `EventBusManager` | public | `void Subscribe<TEvent>(EventTopic<TEvent> topic, Action<TEvent> listener)` | 将回调添加到指定主题。 |
| `EventBusManager` | public | `void Unsubscribe<TEvent>(EventTopic<TEvent> topic, Action<TEvent> listener)` | 移除该主题的一次订阅。 |
| `EventBusManager` | public | `void Publish<TEvent>(EventTopic<TEvent> topic, TEvent eventData)` | 同步通知指定主题的订阅者。 |
| `EventBusManager` | public | `void PublishOnce<TEvent>(EventTopic<TEvent> topic, TEvent eventData)` | 先清空指定主题的订阅，再通知原有订阅者。适合一次改键或一次演出的完成通知。 |
| `EventBusManager` | public | `override void OnDispose()` | Hub 按顺序释放 Manager 时调用，清空字典。 |

订阅和取消订阅都要求传入有效的回调。回调执行期间新增或移除的订阅，会从下一次发布开始生效，也包括回调里发起的另一次发布。回调抛出异常时，异常会传给发布者，本次发布随之结束。

同类型的两个主题各自持有订阅。比如连续播放两段 Timeline，每个句柄只通知自己这一段的 `Ended` 订阅者。场景、音频和播放组件的 Unity 回调是原生事件入口，由对应模块把通知发布到主题。

| 模块 | 入站到派发 |
| --- | --- |
| 资源加载 | Unity 报告场景就绪 → 发布场景和模式 → 核对正在等待的同步请求。 |
| 音频 | Unity 报告资源完成 → 发布到默认库主题 → 安装请求返回的音频库。 |
| 输入 | Unity 记录按钮触发，Hub 采样连续值 → 按原订阅顺序派发。改键应用或取消时，清空本次主题并返回结果。 |
| UI | 面板透明度到零 → 清空本次淡出主题 → 执行完成回调。 |
| 相机 | 相机组停用时发布到本组主题，Manager 收到后解绑。Director 停止后由 Manager 等待播放图退出，再发布当前句柄的 `Ended`。 |
