# CameraManager

`CameraRig` 向 Manager 提供场景中的 Brain、默认机位和机位列表。切镜请求修改 Brain 的可选机位，Timeline 演出把镜头交给已经配置好的 Playable Director。

## 类图

```mermaid
classDiagram
    class CameraManager {
        +CurrentGameplayCameraId string
        +IsSequencePlaying bool
        +BindRig(CameraRig rig) RigBinding
        +SwitchTo(string cameraId) bool
        +UseTemporaryCamera(string cameraId) TemporaryCameraHandle
        +PlayTimeline(PlayableDirector director) SequenceHandle
    }
    class RigBinding {
        +Dispose()
    }
    class TemporaryCameraHandle {
        +Dispose()
    }
    class SequenceHandle {
        +IsDone bool
        +Ended event
        +Stop()
    }
    Singleton <|-- CameraManager
    ManagerHub ..> CameraManager : 驱动生命周期
    CameraManager --> CameraRig : 当前场景相机组
    CameraRig --> CinemachineBrain : 输出和混合
    CameraRig o-- "*" CinemachineVirtualCameraBase : 登记机位
    CameraManager --> RigBinding : 控制绑定的归还
    CameraManager --> TemporaryCameraHandle : 控制临时机位
    CameraManager --> SequenceHandle : 控制一次演出
    SequenceHandle --> PlayableDirector : 持有本次播放
```

## 时序图

```mermaid
sequenceDiagram
    participant G as 场景或游戏流程
    participant M as CameraManager
    participant V as Cinemachine 虚拟相机
    participant D as Playable Director
    participant S as SequenceHandle
    participant H as ManagerHub

    H->>M: OnInit()
    G->>M: BindRig(rig)
    M->>V: 提高默认机位的优先级
    M-->>G: RigBinding
    G->>M: SwitchTo(cameraId)
    M->>V: 调整优先级，由 Brain 混合
    G->>M: UseTemporaryCamera(cameraId)
    M->>V: 提高临时机位的优先级
    M-->>G: TemporaryCameraHandle
    G->>M: PlayTimeline(director)
    M->>D: 从头播放并监听 stopped
    M-->>G: SequenceHandle
    opt 玩家跳过
        G->>S: Stop()
        S->>M: 请求停止该次演出
        M->>D: Stop()
    end
    D-->>M: stopped
    H->>M: 后续的 OnTick(dt)
    M->>M: 确认播放图已退出
    M->>S: Complete()
    S-->>G: 更新 IsDone 并通知 Ended
    Note over M,V: 保留还在借用的临时机位，否则使用当前常用机位
    G->>M: 释放临时机位及场景绑定
    M->>V: 恢复本次改动的优先级
```

## 接入与示例

安装 Core 和相机包后，在 `GameHub.RegisterManagers()` 中调用 `Register(CameraManager.Instance)`。相机管理器位于 `Illu.Camera` 命名空间，`Order` 为 25。

### 配置场景相机组

1. 给主相机添加 `Cinemachine Brain`，再创建需要的 Cinemachine 虚拟相机。
2. 在场景对象上添加「Illu → 相机组 (Camera Rig)」。把 Brain 拖到「相机控制器」，在「机位列表」填入机位 ID 并拖入对应相机。下例用 `wide` 和 `close-up`。
3. 把「默认机位 ID」设为 `wide`。机位 ID 在同一组中必须唯一，并按大小写原样匹配。默认机位需要启用，输出通道要与 Brain 匹配。
4. 要播放演出时，安装 Timeline 并创建 `Playable Director`。把 Timeline 的 Cinemachine Track 绑定到同一个 Brain，在 Shot 片段中选机位。关闭 Director 的 `Play On Awake`，把 `Wrap Mode` 设为 `None`。

### 从游戏脚本切镜或播放演出

把示例保存为 `SceneCameraExample.cs`，挂在场景对象上并拖入相机组。使用演出时，再拖入配置好的 Director。

```csharp
using Illu.Camera;
using UnityEngine;
using UnityEngine.Playables;

public sealed class SceneCameraExample : MonoBehaviour
{
    [SerializeField] private CameraRig rig;
    [SerializeField] private PlayableDirector introDirector;

    private RigBinding _binding;
    private TemporaryCameraHandle _closeUp;
    private SequenceHandle _intro;

    /// <summary>在 Hub 初始化后绑定本场景的相机组。</summary>
    private void Start()
    {
        _binding = CameraManager.Instance.BindRig(rig);
        if (_binding == null)
            Debug.LogError("相机组绑定失败，请检查 Hub 和 Camera Rig 的配置。", this);
    }

    /// <summary>把常用机位切到 wide。</summary>
    public void SwitchToWide() => CameraManager.Instance.SwitchTo("wide");

    /// <summary>借用近景机位，直到调用 EndCloseUp。</summary>
    public void BeginCloseUp() =>
        _closeUp ??= CameraManager.Instance.UseTemporaryCamera("close-up");

    /// <summary>归还近景机位，让 Brain 回到当前选中的常用机位。</summary>
    public void EndCloseUp()
    {
        _closeUp?.Dispose();
        _closeUp = null;
    }

    /// <summary>从头播放开场演出，保存本次播放的句柄。</summary>
    public void PlayIntro()
    {
        if (_intro?.IsDone == false)
            return;

        _intro = CameraManager.Instance.PlayTimeline(introDirector);
    }

    /// <summary>请求提前结束开场演出。</summary>
    public void SkipIntro() => _intro?.Stop();

    /// <summary>离开场景时归还机位和相机组。</summary>
    private void OnDestroy()
    {
        EndCloseUp();
        _binding?.Dispose();
    }
}
```

- `BindRig` 一次绑定一套相机组，成功后会选中默认机位。切换场景时先释放旧绑定，再绑定新相机组。相机组停用时会自动解绑。
- `SwitchTo` 返回 `true` 表示接受了切镜请求，混合由 Brain 负责。临时机位或演出接管画面时，调用它仍可更新稍后要用的常用机位。
- `UseTemporaryCamera` 同时只借出一个机位。释放句柄后归还画面。调用被拒绝时返回 `null`。
- `PlayTimeline` 一次播放一段演出。用句柄的 `Stop()` 跳过，用 `IsDone` 或 `Ended` 等待收尾。每个句柄的 `Ended` 由自己的 EventBus 主题派发一次。Timeline 交还画面后，仍在借用的临时机位优先，否则回到当前常用机位。播放请求被拒绝时返回 `null`。

[相机模块的设计约定和源码入口](../docs/cameramanager/CameraManager.md)
