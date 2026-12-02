# illuFramework

我的 Unity 个人框架。各模块以 UPM 包提供，由 Core 统一驱动已登记的 Manager。

| 包 | Order | 依赖 |
| --- | ---: | --- |
| [`com.illu.managerofmanagers`](#comillumanagerofmanagers) | — | — |
| [`com.illu.inventory`](#comilluinventory) | — | — |
| [`com.illu.eventbus`](#comillueventbus) | 3 | Core |
| [`com.illu.assetload`](#comilluassetload) | 5 | Core、EventBus |
| [`com.illu.objectpool`](#comilluobjectpool) | 6 | Core |
| [`com.illu.json`](#comillujson) | 10 | Core |
| [`com.illu.input`](#comilluinput) | 16（默认） | Core、EventBus、Input System 1.20.0 |
| [`com.illu.audio`](#comilluaudio) | 18 | Core、EventBus、资源加载包 |
| [`com.illu.ui`](#comilluui) | 20 | Core、EventBus |
| [`com.illu.camera`](#comillucamera) | 25 | Core、EventBus、Cinemachine 6.6.0、Director 模块 |

## 安装

Core、格子背包、事件总线、资源加载、对象池、JSON、音频和 UI 的最低 Unity 版本为 6000.0。输入和相机包要求 Unity 6000.6。

在 `Window → Package Manager → + → Add package from git URL` 中安装所需的包。有依赖的包先按表安装所需依赖。项目通过 Git URL 安装时，机器需要已安装 Git。 [Unity Git 依赖说明](https://docs.unity.com/en-us/engine/6000.0/manual/packages-list/upm-git)

```
https://github.com/illusogl/illuFramework.git?path=/com.illu.managerofmanagers
https://github.com/illusogl/illuFramework.git?path=/com.illu.inventory
https://github.com/illusogl/illuFramework.git?path=/com.illu.eventbus
https://github.com/illusogl/illuFramework.git?path=/com.illu.assetload
https://github.com/illusogl/illuFramework.git?path=/com.illu.objectpool
https://github.com/illusogl/illuFramework.git?path=/com.illu.json
https://github.com/illusogl/illuFramework.git?path=/com.illu.input
https://github.com/illusogl/illuFramework.git?path=/com.illu.audio
https://github.com/illusogl/illuFramework.git?path=/com.illu.ui
https://github.com/illusogl/illuFramework.git?path=/com.illu.camera
```

也可以将所需条目添加到 `Packages/manifest.json` 的 `dependencies`。本地开发使用 `Add package from disk`，选择相应包目录下的 `package.json`。

## com.illu.managerofmanagers

Core 负责登记 Manager，并由 Hub 统一初始化、更新和释放。普通 C# 类可继承 `Singleton<T>`，场景组件可继承 `MonoSingleton<T>`。需要由游戏传入配置时可直接实现 `IManager`。

**外部调用**

把派生的 `GameHub` 挂到启动场景的活动根对象。下面以资源管理器为例，使用其他模块时在同一个 `RegisterManagers()` 中继续登记。

```csharp
using Illu.AssetLoad;
using Illu.EventBus;
using ManagerOfManagers.Core;

public sealed class GameHub : ManagerHub
{
    /// <summary>登记本项目使用的 Manager。</summary>
    protected override void RegisterManagers()
    {
        Register(EventBusManager.Instance);
        Register(AssetLoadManager.Instance);
    }
}
```

各实例使用不同的 `Order`。初始化、更新和晚更新按升序执行，释放按降序执行。游戏子类覆写 `Start()` 时，先调 `base.Start()`，再读取设置或发起预加载。两个单例基类提供 `SetActive(bool)`，需要暂停工作的 Manager 在更新回调中检查 `IsActive`。

[类图](com.illu.managerofmanagers/README.md#类图) · [时序图](com.illu.managerofmanagers/README.md#时序图)

## com.illu.inventory

`Inventory`（`Illu.Inventory`）管理玩家的格子背包。游戏数据持有一个背包实例，格子行列从 0 开始。堆叠物品按种类编号查找，装备实现 `IInventoryItemInstance` 并按实例 UUID 查找。两种物品都用 `RowSpan` 和 `ColumnSpan` 表示占用的行数和列数。可堆叠物品可以按坐标分成多堆。

```csharp
using Illu.Inventory;

var bag = new Inventory(rows: 5, columns: 8);
bag.TryAdd("apple", quantity: 2, rowSpan: 1, columnSpan: 2, row: 1, column: 2);
bag.TryAdd("apple", quantity: 5, rowSpan: 1, columnSpan: 2, row: 3, column: 4);

// 点中第二堆时，条目的 Quantity 为 5。
bool found = bag.TryGetSlot(row: 3, column: 5, out InventoryEntry entry);
bool sorted = bag.TrySort((left, right) => right.Quantity.CompareTo(left.Quantity));
```

指定行列放入物品时，坐标表示占用区域的左上角，整块空闲时创建一堆。按格取物时，物品覆盖的任意一格都可使用，数量默认为 1。按物品 ID 查找会返回同种物品的所有堆。

`TrySort` 先合并同种同尺寸的堆，再按给定规则重新摆放，全部放得下时才提交布局。`TryOrganize` 也调用这个入口。

[学习版与方法清单](Study/README.md#格子背包)

## com.illu.eventbus

`EventBusManager`（`Illu.EventBus`）按事件类型通知订阅者，可用于生命值变化、关卡结束等通知。在 `GameHub.RegisterManagers()` 内登记 `EventBusManager.Instance`，然后在 Unity 主线程调用 `Subscribe<TEvent>(listener)`、`Publish(eventData)` 和 `Unsubscribe<TEvent>(listener)`。

场景加载、音频库完成、输入、UI 淡出和相机通知也由 EventBus 派发。模块为各自的请求或实例持有独立主题，主题和全局事件共用同一个字典。

[接入示例和类图](com.illu.eventbus/README.md)

## com.illu.assetload

`AssetLoadManager`（`Illu.AssetLoad`）加载 Unity Resources 和场景。批次按输入顺序处理，同一批内一项结束后再提交下一项。

**外部调用**

把 `AssetLoadManager.Instance` 登记到 Hub。Hub 初始化后，从 Unity 主线程发起请求。资源路径相对 `Resources` 目录，省略文件扩展名。

```csharp
var assets = AssetLoadManager.Instance;
var hud = assets.LoadResource<GameObject>("UI/Hud");
var request = assets.LoadResourceAsync<GameObject>("UI/Menu");
var batch = assets.LoadResourceBatchAsync<GameObject>(new[] { "UI/Hud", "UI/Menu" });
```

- 单项异步请求等待 `isDone` 后读取 `asset`。批次可在协程中 `yield return batch`，再用 `Assets`、`FailureCount`、`IsCanceled` 检查结果。
- 切换场景使用 `LoadScene(buildIndex, mode)`、`LoadSceneAsync(buildIndex, mode)`。同步入口返回 `true` 表示已提交，场景就绪以 `sceneLoaded` 为准。异步入口返回的操作可查询 `progress`、`isDone`。

[类图](com.illu.assetload/README.md#类图) · [时序图](com.illu.assetload/README.md#时序图)

## com.illu.objectpool

`ObjectPoolManager`（`Illu.ObjectPool`）按名字管理 Unity 的 `ObjectPool<GameObject>`。在 `GameHub.RegisterManagers()` 中登记 `ObjectPoolManager.Instance`，再用 `RegisterPool(key, pool)` 登记业务创建的池。用相同的名字调用 `Get(key)` 和 `Release(key, instance)` 借出和归还实例。

[接入示例和类图](com.illu.objectpool/README.md)

## com.illu.json

`JsonManager`（`Illu.Json`）把游戏数据写成 JSON，并从文件恢复为调用方定义的数据类型。默认使用 LitJson，也可选择 Unity JsonUtility。

**外部调用**

把 `JsonManager.Instance` 登记到 Hub。需要在业务 Manager 初始化时读档，就让它的 `Order` 大于 10。

```csharp
JsonManager.Instance.SaveData(myData, "SaveFile");
MyData loaded = JsonManager.Instance.LoadData<MyData>("SaveFile");
```

文件名省略 `.json`。保存写到 `Application.persistentDataPath`，读取优先使用 `StreamingAssets` 中的同名文件，再查持久化目录。两个位置都没有文件时，返回一个新建的 `T`。

[类图](com.illu.json/README.md#类图) · [时序图](com.illu.json/README.md#时序图)

## com.illu.input

`InputManager`（`Illu.Input`）管理玩法动作、控制方案、输入订阅、按键提示和运行时改键。

**外部调用**

启用 Unity Input System，准备独立的动作资产和 `Gameplay` 动作组。在 `GameHub.RegisterManagers()` 中创建 `new InputManager(gameplayActions)`，保存该实例并调用 `Register(input)`。下例使用资产里配置好的 `Keyboard&Mouse` 方案。

```csharp
input.LoadBindingOverrides(savedBindingsJson);
input.SetControlScheme("Keyboard&Mouse");
input.SetGameplayEnabled(true);

// moveAction 和 attackAction 是 Inspector 配置的玩法动作引用。
var move = input.SubscribeValue<Vector2>(moveAction, value => moveDirection = value);
var attack = input.SubscribeButton(attackAction, Attack);

var bindings = input.GetBindings(attackAction, input.CurrentControlScheme);
```

改键前调用 `SetGameplayEnabled(false)`，再把 `GetBindings` 返回的绑定 ID 交给 `BeginRebind(action, bindingId, finished)`。用 `CancelRebind()` 取消，或用 `ResetBinding(action, bindingId)` 恢复默认。游戏层用 `SaveBindingOverrides()` 保存覆盖 JSON，并在确认恢复玩法时重新开启输入。角色退出时释放订阅句柄。

[类图](com.illu.input/README.md#类图) · [时序图](com.illu.input/README.md#时序图)

## com.illu.audio

`AudioManager`（`Illu.Audio`）播放背景音乐、UI 音效和战斗音效。背景音乐支持淡入淡出，池内战斗音效最多同时播放 12 路。

**外部调用**

登记 `AssetLoadManager.Instance` 和 `AudioManager.Instance`。将音频库放在 `Resources/AudioLibrary`，由启动流程在 `base.Start()` 之后调用 `LoadDefaultLibraryAsync()`。已经持有音频库时可用 `SetLibrary(library)`。

```csharp
var audio = AudioManager.Instance;
audio.LoadDefaultLibraryAsync(); // 放在启动流程中

// 下面各行在对应的播放或设置事件中调用。
audio.PlayBgm("Forest");
audio.PlayUi("Click");
audio.PlaySfx("Player", "Sword_1");
audio.PlaySfxAt(enemyPosition, "Enemy", "GetHit_1");
audio.PlaySfxOn(enemySource, "Enemy", "GetHit_1");
audio.SetChannelVolume(AudioChannel.Bgm, 0.6f);
```

默认库加载中会暂存最新的 BGM 请求。`PlaySfxAt` 在世界坐标播放，`PlaySfxOn` 使用调用方提供的 `AudioSource`。用 `StopBgm()`、`StopAllSfx()`、`GetChannelVolume(channel)` 停止播放或读取音量。

[类图](com.illu.audio/README.md#类图) · [时序图](com.illu.audio/README.md#时序图)

## com.illu.ui

`UIManager`（`Illu.UI`）按面板类型管理实例。`BasePanel` 提供通过 CanvasGroup 淡入淡出的基础逻辑。

**外部调用**

登记 `UIManager.Instance`。在启动场景放置名为 `Canvas` 的活动根对象。面板脚本继承 `BasePanel` 并实现 `Init()`，把预制体放到 `Resources/UI/面板类名`。

```csharp
var ui = UIManager.Instance;
KeySettingPanel panel = ui.ShowPanel<KeySettingPanel>();
KeySettingPanel existing = ui.GetPanel<KeySettingPanel>();
ui.HidePanel<KeySettingPanel>();
```

`ShowPanel<T>()` 复用已经创建的同类面板。`GetPanel<T>()` 找不到时返回 `null`。`HidePanel<T>()` 默认淡出后销毁，传 `false` 时直接销毁。

[类图](com.illu.ui/README.md#类图) · [时序图](com.illu.ui/README.md#时序图)

## com.illu.camera

`CameraManager`（`Illu.Camera`）用 Cinemachine 管理常用机位和临时镜头，也能通过 Playable Director 播放一次性 Timeline 演出。

**外部调用**

登记 `CameraManager.Instance`。在场景的 `CameraRig` 中绑定主相机上的 Cinemachine Brain，在机位列表登记 ID 并指定默认机位。Hub 初始化后再绑定相机组。

```csharp
var camera = CameraManager.Instance;
var binding = camera.BindRig(rig);
camera.SwitchTo("wide");

// 开始特写时保存句柄，结束特写时调用 closeUp?.Dispose()。
var closeUp = camera.UseTemporaryCamera("close-up");

// 开演时保存句柄，玩家跳过时调用 intro?.Stop()。
var intro = camera.PlayTimeline(introDirector);
```

切换场景时用 `binding?.Dispose()` 释放旧绑定。Timeline 句柄通过 `IsDone`、`Ended` 报告收尾，场景配置和完整组件示例见包内文档。

[类图](com.illu.camera/README.md#类图) · [时序图](com.illu.camera/README.md#时序图)

## 开发顺序

按 asmdef 确定依赖，先验证可复用的底层模块，再接上层 Manager 和游戏启动流程。音频的接入顺序是 Core、资源加载、音频、游戏启动流程。
