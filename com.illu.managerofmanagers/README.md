# Manager of Managers

`ManagerHub` 接收 Unity 生命周期，并调用游戏登记的 `IManager`。普通 C# 单例首次访问 `Instance` 时创建，场景单例在 `Awake` 确立身份。`GameHub` 是游戏项目里派生的 Hub。

## 类图

```mermaid
classDiagram
    class IManager {
        <<interface>>
        +Order int
        +OnInit()
        +OnTick(float dt)
        +OnLateTick(float dt)
        +OnDispose()
    }
    class Singleton~T~ {
        +Instance T
        +SetActive(bool active)
    }
    class MonoSingleton~T~ {
        +Instance T
        +Ensure(string goName) T
        +SetActive(bool active)
    }
    class ManagerHub {
        +Managers IReadOnlyList~IManager~
        #RegisterManagers()
        #Register(IManager manager)
    }
    class GameHub
    IManager <|.. Singleton
    IManager <|.. MonoSingleton
    MonoBehaviour <|-- MonoSingleton
    MonoSingleton <|-- ManagerHub
    ManagerHub <|-- GameHub
    ManagerHub o-- "*" IManager : 登记并调度
```

## 时序图

```mermaid
sequenceDiagram
    participant U as Unity
    participant H as ManagerHub
    participant G as GameHub
    participant M as 已登记的 Manager

    U->>H: Awake
    H->>H: 确立 Hub 实例并跨场景保留
    U->>H: Start
    H->>G: RegisterManagers()
    G->>H: Register(manager)
    H->>H: 按 Order 排序
    loop Order 升序
        H->>M: OnInit()
    end
    loop 每帧
        U->>H: Update / LateUpdate
        H->>M: 按升序调用 OnTick / OnLateTick
    end
    U->>H: OnDestroy
    loop Order 降序
        H->>M: OnDispose()
    end
```

`RegisterManagers()` 是游戏填写注册清单的入口。同一个实例重复提交只登记一次。两个实例的 `Order` 相同时，保留先登记的实例并记录错误。两个帧回调接收的时间间隔单位为秒。
