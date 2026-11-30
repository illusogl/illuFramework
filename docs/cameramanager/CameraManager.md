# CameraManager

`CameraManager` 是 illuFramework 的独立相机模块，位于 `com.illu.camera`。它接收切镜和播演出请求，让 Cinemachine 输出画面。模块依赖 `ManagerOfManagers.Core`、Cinemachine 和 Unity 的 Playables API。项目用 Timeline 配置演出，再把配好的 Director 交给模块。

## 类图

![CameraManager 类图](class.png)

<details>
<summary>Mermaid 源码</summary>

~~~mermaid
classDiagram
    direction TB
    class ManagerHub
    class Singleton~T~
    class CameraManager {
        -cameras : Dictionary~string, CinemachineVirtualCameraBase~
        -gameplayCameraId : string
        -temporaryCamera : TemporaryCameraHandle
        -sequence : SequenceHandle
        +CurrentGameplayCameraId
        +IsSequencePlaying
        +BindRig(rig) RigBinding
        +SwitchTo(cameraId) bool
        +UseTemporaryCamera(cameraId) TemporaryCameraHandle
        +PlayTimeline(director) SequenceHandle
    }
    class CameraRig {
        Brain
        DefaultCameraId
        机位列表（ID 与组件）
    }
    class RigBinding {
        +Dispose()
    }
    class TemporaryCameraHandle {
        +Dispose()
    }
    class SequenceHandle {
        +Stop()
        +IsDone
        +Ended
    }
    class CinemachineBrain
    class CinemachineVirtualCameraBase {
        Priority
    }
    class PlayableDirector

    Singleton <|-- CameraManager
    ManagerHub ..> CameraManager : 初始化与释放
    CameraManager --> CameraRig : 读取场景配置
    CameraManager --> CinemachineVirtualCameraBase : 按 ID 查找机位
    CameraManager ..> RigBinding : 创建绑定句柄
    CameraManager ..> TemporaryCameraHandle : 借用机位
    CameraManager ..> SequenceHandle : 开始演出
    CameraRig --> CinemachineBrain : 指定输出
    CinemachineBrain ..> CinemachineVirtualCameraBase : 选镜头并混合
    SequenceHandle --> PlayableDirector : 跟踪本次播放
~~~

</details>

## 流程图

![CameraManager 流程图](flow.png)

<details>
<summary>Mermaid 源码</summary>

~~~mermaid
flowchart TB
    START["Hub 完成初始化"] --> BIND["BindRig<br/>校验配置并填入机位字典"]
    BIND --> BASE["默认机位成为常用机位"]
    BASE --> READY["接收调用"]
    READY --> SWITCH["SwitchTo<br/>更新常用机位"]
    READY --> TEMP["UseTemporaryCamera<br/>借用一个临时机位"]
    READY --> PLAY["PlayTimeline<br/>用已绑定的 Director 播放演出"]
    TEMP --> RELEASE["释放临时句柄"]
    PLAY --> SHOT["有生效的镜头片段时<br/>Timeline 接管画面"]
    SHOT --> STOP["自然结束或提前停止<br/>释放播放并清理订阅"]

    SWITCH --> SELECT{"还有有效的临时机位吗？"}
    TEMP --> SELECT
    RELEASE --> SELECT
    STOP --> SELECT
    SELECT -->|有| USE_TEMP["临时机位优先"]
    SELECT -->|没有| USE_BASE["使用最新的常用机位"]
    USE_TEMP --> BRAIN["Brain 负责选镜头和混合<br/>有生效的 Timeline 镜头片段时由 Timeline 控制"]
    USE_BASE --> BRAIN
    BIND -. 场景解绑或 Hub 销毁 .-> CLEAN["停止演出、释放绑定<br/>恢复优先级并清空机位字典"]
~~~

</details>

## 开工约定

| 调用 | 首版约定 |
| --- | --- |
| `BindRig(rig)` | Hub 初始化后由场景入口调用。一次绑定一套配置和一个 Brain。同一次绑定内机位 ID 唯一，默认机位必须已经登记、可用并能交给这个 Brain 出画。其他机位在选中时再检查。场景退出时释放它。 |
| `SwitchTo(cameraId)` | 接受到有效 ID 就更新常用机位。临时镜头或演出期间也能更新。返回成功表示请求已接受，Brain 随后按配置混合。 |
| `UseTemporaryCamera(cameraId)` | 首版只借出一个临时机位。释放句柄时结束本次借用。演出中临时机位仍可持有或释放，交还画面时以它是否仍有效为准。 |
| `PlayTimeline(director)` | 调用方传入已配好轨道与引用的 Director。首版同时只播放一段。由本次句柄停止或观察结束，结束信号在清理完本次播放后发出。 |

- 机位 ID 按原样查字典，空格和大小写都算在内。缺机位、重复 ID、没有绑定或对应席位已被占用时，返回失败并保留当前状态。SwitchTo 返回 false，其他入口返回 null。
- 改优先级时保存机位原来的设置。切走或解绑时恢复。Brain 继续使用项目配置的默认混合和指定机位混合。
- 演出用一次性播放配置，播完时交还画面。镜头轨没有生效片段时，Brain 从临时机位和当前常用机位中选取。主动停止、自然结束和场景退出共用一条清理路径。旧句柄重复释放不会影响后续调用。 [Unity · Timeline 与 Cinemachine](https://docs.unity3d.com/Packages/com.unity.cinemachine@6.6/manual/concept-timeline.html)

## 接入方法

1. 安装 Core，再安装相机包。本地开发可用 Package Manager 的 Add package from disk，选择相机包的 package.json。相机包声明了 Cinemachine 6.6.0 依赖。需要制作演出时，项目再启用 Timeline。
2. 在项目的 `GameHub.RegisterManagers()` 中注册 `CameraManager.Instance`。默认 `Order` 为 25，项目中其他 Manager 需要使用不同的 `Order`。
3. 在场景对象上添加「Illu → 相机组 (Camera Rig)」。拖入主相机上的「相机控制器」，在「机位列表」中登记 ID 和虚拟相机，再填写「默认机位 ID」。机位需属于该 Brain 的输出通道，普通机位和管理型机位都从顶层登记。
4. Hub 初始化完成后调用 `BindRig(rig)`。场景可以保存并释放返回的 `RigBinding`。相机组被停用或卸载时也会自动解绑。

制作 Timeline 演出时，把 Cinemachine Track 绑定到本场景的 Brain，在 Shot 片段里指定机位。Director 的 `Play On Awake` 关掉，`Wrap Mode` 选 `None`。脚本调用 `PlayTimeline` 之后，可用返回的句柄观察 `IsDone` 或订阅 `Ended`。跳过时调用这个句柄的 `Stop()`。Unity 退出播放图后，句柄才报告结束。

## 阅读顺序

1. [CameraRig.cs](../../com.illu.camera/Runtime/CameraRig.cs) 看场景怎么提供 Brain、默认机位和机位列表。
2. [CameraManager.cs](../../com.illu.camera/Runtime/CameraManager.cs) 从 BindRig 开始，接着看 SwitchTo 和 UseTemporaryCamera，最后读 ApplyCameraSelection 和 SetPreferredCamera。
3. [CameraManager.Timeline.cs](../../com.illu.camera/Runtime/CameraManager.Timeline.cs) 从 PlayTimeline 开始，接着看 StopSequence、UpdateTimeline 和 FinishSequence。它和 CameraManager.cs 是同一个类的两部分。
4. [CameraHandles.cs](../../com.illu.camera/Runtime/CameraHandles.cs) 看怎么解除相机组绑定、归还临时机位和等待演出结束。
