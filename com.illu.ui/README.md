# UIManager

`UIManager` 维护常驻 Canvas 和面板实例表。业务面板沿用 `BasePanel` 的每帧淡变，在自己的 `Init()` 中初始化控件。

## 类图

```mermaid
classDiagram
    class UIManager {
        +Order int
        +ShowPanel() T
        +HidePanel(bool isFade)
        +GetPanel() T
    }
    class BasePanel {
        <<abstract>>
        +Init()
        +ShowMe()
        +HideMe(UnityAction callback)
    }
    Singleton <|-- UIManager
    ManagerHub ..> UIManager : 初始化
    UIManager --> Transform : Canvas 根节点
    UIManager o-- "*" BasePanel : 按类名缓存
    MonoBehaviour <|-- BasePanel
    BasePanel --> CanvasGroup : 控制透明度
    BasePanel <|-- GamePanel
```

## 时序图

```mermaid
sequenceDiagram
    participant H as ManagerHub
    participant G as 游戏代码
    participant U as UIManager
    participant R as Unity Resources
    participant P as BasePanel

    H->>U: OnInit()
    U->>U: 查找 Canvas 并跨场景保留
    G->>U: ShowPanel()
    alt 已登记该类型面板
        U-->>G: 返回已有面板
    else 首次显示
        U->>R: 加载 Resources/UI/面板类名
        U->>P: 实例化并挂到 Canvas
        U->>U: 把面板加入实例表
        U->>P: ShowMe()
        U-->>G: 返回新面板
    end
    G->>U: HidePanel(isFade)
    alt 面板存在且需要淡出
        U->>P: HideMe(销毁回调)
        P-->>U: alpha 为 0 时回调
        U->>U: 销毁面板并清除记录
    else 面板存在且直接关闭
        U->>U: 销毁面板并清除记录
    end
```

`GetPanel<T>()` 查询实例表。面板打算立即再次显示时，可以等上一次淡出和清理完成后再调用显示入口。
