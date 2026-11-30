# illuFramework

我的 Unity 个人框架。每个模块对应一个 UPM 包，功能包使用 `com.illu.managerofmanagers`（下文称 Core）提供的 Manager 生命周期。

| 包 | Order | 功能 | 依赖 |
| --- | ---: | --- | --- |
| [`com.illu.managerofmanagers`](./com.illu.managerofmanagers) | — | 统一登记、初始化、更新和释放 Manager，提供纯 C# 与 MonoBehaviour 单例 | 无 |
| [`com.illu.assetload`](./com.illu.assetload) | 5 | `AssetLoadManager` 提供 Resources 单项、批量加载及场景加载 | `Core` |
| [`com.illu.json`](./com.illu.json) | 10 | `JsonManager` 读写 JSON 存档，内置 LitJson | `Core` |
| [`com.illu.input`](./com.illu.input) | 16（默认） | `InputManager` 管理玩法动作、控制方案、改键和按键提示 | `Core`、Input System |
| [`com.illu.audio`](./com.illu.audio) | 18 | `AudioManager` 加载音频库，播放 BGM、战斗音效和 UI 音效 | `Core`、`com.illu.assetload` |
| [`com.illu.ui`](./com.illu.ui) | 20 | `UIManager` 管理跨场景 Canvas、面板实例和显隐 | `Core` |
| [`com.illu.camera`](./com.illu.camera) | 25 | `CameraManager` 管理常用机位、临时镜头和 Timeline 演出 | `Core`、Cinemachine、Director 模块 |

## 安装（Unity 6）

在 `Window → Package Manager → + → Add package from git URL` 按依赖顺序安装。先装 Core。使用音频时，先装资源加载包，再装音频包。本地开发可选 `Add package from disk`，打开对应包目录下的 `package.json`。

输入和相机包要求 Unity 6000.6。输入包声明 Input System 1.20.0，相机包声明 Cinemachine 6.6.0 和 Unity 内置的 Director 模块。其他包要求 Unity 6000.0。

```
# 基础包（必装）
https://github.com/illusogl/illuFramework.git?path=/com.illu.managerofmanagers

# 资源加载包（音频包依赖）
https://github.com/illusogl/illuFramework.git?path=/com.illu.assetload

# 功能包（用到哪个装哪个）
https://github.com/illusogl/illuFramework.git?path=/com.illu.json
https://github.com/illusogl/illuFramework.git?path=/com.illu.ui
https://github.com/illusogl/illuFramework.git?path=/com.illu.audio
https://github.com/illusogl/illuFramework.git?path=/com.illu.input
https://github.com/illusogl/illuFramework.git?path=/com.illu.camera
```

通过 Git 安装时，在项目的 `manifest.json` 中为每个依赖包单独登记地址。 [Unity Git 依赖说明](https://docs.unity.com/en-us/engine/6000.0/manual/packages-list/upm-git)

也可以一次写入 `Packages/manifest.json` 的 `dependencies`。下例安装音频和它的两个依赖包。

```json
"com.illu.managerofmanagers": "https://github.com/illusogl/illuFramework.git?path=/com.illu.managerofmanagers",
"com.illu.assetload": "https://github.com/illusogl/illuFramework.git?path=/com.illu.assetload",
"com.illu.audio": "https://github.com/illusogl/illuFramework.git?path=/com.illu.audio"
```

通过 Git URL 安装需要本机已安装 Git。

## 开发顺序

动手前按 asmdef 梳理引用，先实现并验证底层依赖，再接入上层 Manager，最后接入游戏层。当前音频链按 Core、AssetLoad、Audio、游戏启动流程的顺序开发。

如果某个 Manager 缺少可复用的底层能力，先指出具体缺口和调用场景，再确定是否独立成组件。

阅读 Manager 源码时，先看状态字段和 `Manager 生命周期`，再按 `#region` 跳到资源加载、音频播放、改键等入口。公开方法的中文 XML 注释说明参数和返回值。

## com.illu.managerofmanagers 用法速览

在启动场景中放置一个派生的 `GameHub`。在 `RegisterManagers()` 中登记游戏用到的 Manager。纯 C# Manager 可继承 `Singleton<T>`，场景组件可继承 `MonoSingleton<T>`。需要由游戏传入配置时，可直接实现 `IManager`，例如输入模块。

```csharp
using ManagerOfManagers.Core;

public sealed class SampleManager : Singleton<SampleManager>
{
    private SampleManager() { }

    public override int Order => 40;
}

public sealed class SampleSceneManager : MonoSingleton<SampleSceneManager>
{
    public override int Order => 50;
}

public sealed class GameHub : ManagerHub
{
    protected override void RegisterManagers()
    {
        Register(SampleManager.Instance);
        Register(SampleSceneManager.Instance);
    }
}
```

- 把 `GameHub` 和需要注册的 `SampleSceneManager` 挂到启动场景的活动对象上。`Awake` 确立单例身份，Hub 在 `Start` 阶段登记和初始化。游戏子类覆写 `Start()` 时，先调 `base.Start()`，再读设置或发起资源预加载。
- Hub 按 `Order` 升序调用 `OnInit`、`OnTick` 和 `OnLateTick`，销毁时逆序调用 `OnDispose`。两个不同实例使用同一个 `Order` 时，Hub 记录错误并保留先登记的一项。
- 已登记的 Manager 由 Hub 的每帧更新统一驱动。`OnTick(float dt)` 和 `OnLateTick(float dt)` 的时间间隔单位都是秒。

### 激活与失活

两个单例基类提供 `SetActive(bool)`。状态实际变化时触发一次 `OnActivate` 或 `OnDeactivate`。需要暂停自身工作的 Manager，在对应更新回调中检查 `IsActive`。恢复时沿用原实例和已初始化的数据。

## com.illu.camera 用法速览

在 Hub 注册 `CameraManager.Instance`。在场景的 `CameraRig` 上配置 Cinemachine Brain、默认机位和各机位 ID。Hub 初始化后调用 `BindRig(rig)`，并在场景退出时释放绑定句柄。用 `SwitchTo(cameraId)` 选择常用机位，或用 `UseTemporaryCamera(cameraId)` 借用临时机位，释放句柄后归还画面。

制作演出时启用 Timeline，在 Playable Director 上关掉 `Play On Awake` 并把 `Wrap Mode` 设为 `None`。调用 `PlayTimeline(director)` 后，可用返回的句柄等待结束或提前停止。

[相机组接入方法、类图与流程图](docs/cameramanager/CameraManager.md)

## com.illu.json / com.illu.ui 用法速览

把需要的 `JsonManager.Instance` 和 `UIManager.Instance` 登记到 Hub。存档写到 `Application.persistentDataPath`。读取时先查 `StreamingAssets` 下的同名文件，再查持久化目录，两处都没有时返回新对象。UI 需要启动场景中名为 `Canvas` 的活动根对象，以及 `Resources/UI/面板类名` 下的预制体。

```csharp
using Illu.Json;
using Illu.UI;

JsonManager.Instance.SaveData(myData, "SaveFile");
MyData d = JsonManager.Instance.LoadData<MyData>("SaveFile");

KeySettingPanel p = UIManager.Instance.ShowPanel<KeySettingPanel>();
UIManager.Instance.HidePanel<KeySettingPanel>();

// 自定义面板继承 BasePanel（CanvasGroup 淡入淡出已内置）
public class KeySettingPanel : BasePanel
{
    public override void Init() { }
}
```

## com.illu.assetload 用法速览

把 `AssetLoadManager.Instance` 注册到游戏的 Hub。它的 Order 为 5。Hub 初始化完成后，可以从游戏启动流程或加载面板提交请求。

- 单项资源用 `LoadResource<T>()` 或 `LoadResourceAsync<T>()`。
- 批次用 `LoadResourceBatchAsync<T>()`。等待结算后用 `Assets` 按输入索引取结果，用 `FailureCount` 和 `IsCanceled` 判断批次结果。
- 场景用 `LoadScene()` 或 `LoadSceneAsync()`。同步入口返回 `true` 表示已提交，场景就绪以 `sceneLoaded` 为准。

[资源加载接口、类图与时序图](docs/assetloadmanager/AssetLoadManager.md)

## com.illu.audio 用法速览

注册 `AssetLoadManager.Instance`（Order 5）和 `AudioManager.Instance`（Order 18）。从 `0.2.0` 开始，启动流程要在 Hub 完成初始化后显式预加载默认音频库，例如在 `GameHub.Start()` 调完 `base.Start()` 之后。

```csharp
using Illu.Audio;

// 配置：ScriptableObject 放 Resources/AudioLibrary（组 → key → clip）
// 组：BGM / UI / Player / Enemy / FootStep ...
// 通道：Bgm / Sfx / Ui（决定用哪个源与通道音量）

AudioManager.Instance.LoadDefaultLibraryAsync();                // 由启动流程调用一次
AudioManager.Instance.PlayBgm("Forest");                        // 淡入；切歌自动淡出旧曲
AudioManager.Instance.PlayUi("Click");                          // UI 组 + Ui 通道
AudioManager.Instance.PlaySfx("Player", "Sword_1");             // 2D，声部池并发
AudioManager.Instance.PlaySfxAt(pos, "Enemy", "GetHit_1");      // 3D，池内 voice
AudioManager.Instance.PlaySfxOn(enemySource, "Enemy", "GetHit_1"); // 跟随角色移动的源
AudioManager.Instance.StopAllSfx();
```

- Sfx 是 **12 个 voice 的声部池**：空闲优先，全忙抢占最早开始的一条；
  `ActiveSfxCount` 可查询，**不排队**（排队会让打击音效延迟）。
- 播放入口自行处理库状态。库加载中会暂存最新的 BGM 请求，空库时跳过音效；默认库加载失败时记录一次警告。
- 已有库但缺组或缺键时记录配置错误，保留当前 BGM。
- `AudioManager` 自建 `[Audio]` 对象和播放器。也可以调用 `SetLibrary()` 装入调用方准备好的库。

[音频类图与播放时序图](docs/audiomanager/AudioManager.md)

## com.illu.input 用法速览

在项目中启用 Unity Input System，创建含 `Gameplay` 动作组的独立动作资产。将它传给 `new InputManager(gameplayActions)`，在 `GameHub.RegisterManagers()` 里保存实例并登记。示例中的 `gameHub.Input` 指这个实例。下面各段在对应的游戏流程或界面回调中调用。

```csharp
using Illu.Input;
using UnityEngine;

// Hub 初始化完成后，从玩家存档恢复键位和控制方案。
// 本例的动作资产定义了 Keyboard&Mouse 和 Gamepad 两个方案。
InputManager input = gameHub.Input;
input.LoadBindingOverrides(savedBindingsJson);
if (!input.SetControlScheme(savedScheme))
    input.SetControlScheme("Keyboard&Mouse");
input.SetGameplayEnabled(true);

// 角色就绪时订阅。动作引用由 Inspector 配置。
var moveSubscription = input.SubscribeValue<Vector2>(moveAction, value => moveDirection = value);
var attackSubscription = input.SubscribeButton(attackAction, Attack);

// 打开引导 UI 时查询键名，此处取当前方案的第一条绑定。
var bindings = input.GetBindings(interactAction, input.CurrentControlScheme);
if (bindings.Count > 0)
    hintLabel.text = $"按 {bindings[0].DisplayName} 交互";

// 玩家选择改键时，玩法已经暂停。selectedBinding 来自同一动作的绑定列表。
input.BeginRebind(interactAction, selectedBinding.Id, applied =>
{
    if (applied)
        SaveInputSettings(input.SaveBindingOverrides(), input.CurrentControlScheme);
});

// 下面各行分别在对应的操作发生时执行。
// input.SetGameplayEnabled(false);                  // 暂停玩法
// input.SetGameplayEnabled(true);                   // 玩家选择继续游戏
// input.SetControlScheme("Gamepad");               // 玩家切换到手柄
// input.CancelRebind();                             // 设置面板取消改键
// input.ResetBinding(interactAction, selectedBinding.Id); // 恢复该条绑定的默认键
// moveSubscription.Dispose();                      // 角色退出时解绑
// attackSubscription.Dispose();
```

`SaveInputSettings` 由游戏项目实现。玩家改键、还原键位或切换方案后，项目可以保存绑定覆盖 JSON 和方案名，并刷新已有的按键提示。

[输入接口、类图与时序图](docs/inputmanager/InputManager.md)

在游戏项目中定义存档结构，例如 `GameData`。需要在业务 Manager 的 `OnInit()` 中读档时，把它的 `Order` 设在 `JsonManager`（10）之后。
