# InputManager

由游戏用独立的 `InputActionAsset` 创建实例并登记给 Hub。Manager 管理玩法动作组，向角色派发输入，也向设置界面提供绑定查询和改键。

## 类图

```mermaid
classDiagram
    class InputManager {
        +SetGameplayEnabled(bool enabled)
        +SetControlScheme(string schemeName) bool
        +SubscribeButton(reference, handler) IDisposable
        +SubscribeValue(reference, handler) IDisposable
        +GetBindings(reference, schemeName) IReadOnlyList~BindingSlot~
        +BeginRebind(reference, bindingId, finished) bool
        +SaveBindingOverrides() string
    }
    class BindingSlot {
        +Id Guid
        +PartName string
        +DisplayName string
    }
    class Subscription {
        <<abstract>>
        +Tick()
        +Reset()
        +Dispose()
    }
    IManager <|.. InputManager
    ManagerHub ..> InputManager : 调用生命周期
    InputManager --> InputActionAsset : 玩法资产
    InputActionAsset o-- InputActionMap : Gameplay
    InputManager ..> BindingSlot : 输出绑定信息
    InputManager *-- "*" Subscription : 管理订阅
    Subscription <|-- ButtonSubscription
    Subscription <|-- ValueSubscription
    InputManager o-- RebindingOperation : 当前改键
```

## 时序图

```mermaid
sequenceDiagram
    participant H as ManagerHub
    participant G as 游戏流程和设置界面
    participant I as InputManager
    participant U as Unity Input System

    H->>I: OnInit()
    I->>U: 停用 Gameplay 并清理旧覆盖
    G->>I: LoadBindingOverrides(json) / SetControlScheme(name)
    G->>I: SetGameplayEnabled(true)
    G->>I: SubscribeButton / SubscribeValue
    loop 玩法运行
        H->>I: OnTick(dt)
        I-->>G: 派发按钮触发和连续值变化
    end
    G->>I: GetBindings(action, scheme)
    I-->>G: 按键名和绑定 ID
    G->>I: SetGameplayEnabled(false)
    G->>I: BeginRebind(action, id, finished)
    I->>U: 开始交互式改键
    alt 改键完成
        U-->>I: OnComplete
        I-->>G: finished(true)
        G->>I: SaveBindingOverrides() 并交给存档
    else 玩家取消或按 Escape
        U-->>I: OnCancel
        I-->>G: finished(false)
    end
    G->>I: 玩家选择继续时恢复玩法输入
```

订阅句柄由调用方释放。改键结束后，游戏代码决定什么时候恢复输入。 [输入模块详细接入方法和测试记录](../docs/inputmanager/InputManager.md)
