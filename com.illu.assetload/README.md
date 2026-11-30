# AssetLoadManager

Hub 初始化后，游戏从 Unity 主线程提交资源或场景请求。加载 API 使用 Unity 的 Resources 和 SceneManager。`ResourceLoadBatch` 保存原顺序结果，可由协程等待。

## 类图

```mermaid
classDiagram
    class AssetLoadManager {
        +Order int
        +LoadResource(path) Object
        +LoadResourceAsync(path) ResourceRequest
        +LoadResourceBatchAsync(paths) ResourceLoadBatch
        +LoadScene(buildIndex, mode) bool
        +LoadSceneAsync(buildIndex, mode) AsyncOperation
    }
    class ResourceLoadBatch {
        +Assets IReadOnlyList~Object~
        +Progress float
        +FailureCount int
        +IsDone bool
        +IsCanceled bool
    }
    Singleton <|-- AssetLoadManager
    ManagerHub ..> AssetLoadManager : 驱动生命周期
    AssetLoadManager o-- ResourceLoadBatch : 推进当前批次
    CustomYieldInstruction <|-- ResourceLoadBatch
    AssetLoadManager ..> Resources : 单项 load
    ResourceLoadBatch ..> Resources : 逐项 load
    AssetLoadManager ..> SceneManager : 加载与监听场景
```

## 时序图

```mermaid
sequenceDiagram
    participant G as 游戏加载流程
    participant H as ManagerHub
    participant A as AssetLoadManager
    participant B as ResourceLoadBatch
    participant R as Unity Resources

    H->>A: OnInit()
    G->>A: LoadResourceBatchAsync(paths)
    alt 路径有效且可以接收批次
        A->>B: 用路径快照创建结果槽
        A-->>G: 返回批次
        loop 每帧推进当前批次
            H->>A: OnTick(dt)
            A->>B: Advance()
            opt 在途请求已完成
                B->>B: 按原索引填入资源或记录失败
            end
            opt 当前没有在途请求且还有路径
                B->>R: LoadAsync(path, type)
                R-->>B: ResourceRequest
            end
        end
        G->>B: 用 IsCanceled、FailureCount 和 Assets 读取结果
    else 批次被拒绝
        A-->>G: null
    end
```

场景同步入口先检查在途加载，再调用 Unity，并通过 `sceneLoaded` 匹配场景是否就绪。Hub 释放时会结束批次等待，已完成的结果仍可读取。 [资源加载、音频库启动及场景加载的详细时序](../docs/assetloadmanager/AssetLoadManager.md)
