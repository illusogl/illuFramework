# AudioManager

`AudioLibrary` 把音频素材按组和键组织。`AudioManager` 用独立播放器处理 BGM 和 UI 音效，并维护 12 路战斗音效播放器。

## 类图

```mermaid
classDiagram
    class AudioManager {
        +LoadDefaultLibraryAsync() ResourceRequest
        +SetLibrary(AudioLibrary library)
        +PlayBgm(string name, float fade)
        +PlaySfx(string group, string name, float volume)
        +PlayUi(string name, float volume)
    }
    class AudioLibrary {
        +Validate()
        +TryGet(groupId, key, clip) bool
    }
    Singleton <|-- AudioManager
    ManagerHub ..> AudioManager : 初始化与帧更新
    AudioManager ..> AssetLoadManager : 异步加载默认库
    AudioManager --> AudioLibrary : 按组和键查找
    ScriptableObject <|-- AudioLibrary
    AudioLibrary *-- "*" AudioGroup
    AudioGroup *-- "*" AudioEntry
    AudioEntry --> AudioClip
    AudioManager o-- "*" AudioSource : BGM、UI 和音效池
```

## 时序图

```mermaid
sequenceDiagram
    participant G as 游戏启动流程
    participant H as ManagerHub
    participant A as AudioManager
    participant L as AssetLoadManager
    participant R as ResourceRequest
    participant B as BGM AudioSource

    H->>L: OnInit()
    H->>A: OnInit()
    A->>A: 建立 BGM、UI 和音效池播放器
    G->>A: LoadDefaultLibraryAsync()
    A->>L: LoadResourceAsync(AudioLibrary)
    L-->>A: ResourceRequest
    A->>R: 订阅 completed
    opt 加载中有 BGM 请求
        G->>A: PlayBgm(name)
        A->>A: 暂存最新曲名
    end
    R-->>A: completed
    alt 找到默认库
        A->>A: 安装并校验音频库
        opt 有暂存曲目且库中包含该曲目
            A->>B: 从零音量开始播放
            loop 淡入期间
                H->>A: OnTick(dt)
                A->>B: 应用当前音量
            end
        end
    else 默认库缺失
        A->>A: 记录警告并清理加载请求
    end
```

切歌时先把正在播放的曲目淡出，再淡入新曲。音效池全忙时，复用最早开始播放的声部。 [UI、BGM 和 SFX 的详细播放时序](../docs/audiomanager/AudioManager.md)
