# Object Pool

`ObjectPoolManager` 按名字保存 Unity 自带的 `ObjectPool<GameObject>`。字典里的 `ObjectPool` 是这个类型的别名。

## 接入

先安装 Core，再安装本包。在 `GameHub.RegisterManagers()` 中调用 `Register(ObjectPoolManager.Instance)`。业务程序集使用 asmdef 时，添加对 `Illu.ObjectPool` 的引用。

以下代码使用业务已经拿到的 `bulletPrefab`，在 Unity 主线程登记、借出和归还。

```csharp
using Illu.ObjectPool;
using UnityEngine;
using UnityEngine.Pool;

var pools = ObjectPoolManager.Instance;
var bulletPool = new ObjectPool<GameObject>(
    createFunc: () => Object.Instantiate(bulletPrefab),
    actionOnGet: bullet => bullet.SetActive(true),
    actionOnRelease: bullet => bullet.SetActive(false),
    actionOnDestroy: bullet => Object.Destroy(bullet),
    defaultCapacity: 10,
    maxSize: 64);

pools.RegisterPool("PlayerBullet", bulletPool);

// 发射时借出，命中或飞行结束时归还。
GameObject bullet = pools.Get("PlayerBullet");
pools.Release("PlayerBullet", bullet);
```

`defaultCapacity` 是池内部容器的初始容量。第一次借出时才创建实例。归还时如果池中的闲置实例已达到 `maxSize`，Unity 会对本次归还的实例调用销毁回调。

池的名字区分大小写，每个原生池登记一次。借用方持有实例期间负责它的状态，用原池名归还一次。池回调同步执行，回调内处理对应实例，借还和移除池由外层业务发起。

场景里的对象池应在场景卸载前归还所有实例并移除池。Hub 退出时会清理闲置实例，仍借在外的实例由借用方收尾。

## 类图

```mermaid
classDiagram
    class Singleton~T~
    class ObjectPoolManager {
        -Dictionary _pools
        +int Order
        +RegisterPool(key, pool) void
        +Get(key) GameObject
        +Release(key, instance) void
        +RemovePool(key) bool
        +OnDispose() void
    }
    class ObjectPool~GameObject~
    Singleton <|-- ObjectPoolManager
    ObjectPoolManager --> ObjectPool : 按名字持有
```

## 调用规则

| 方法 | 行为 |
| --- | --- |
| `void RegisterPool(string key, ObjectPool<GameObject> pool)` | 将池放进字典。重复登记会抛出异常，原记录保留。 |
| `GameObject Get(string key)` | 查表后调用 Unity 的 `Get()`。池空时由 Unity 创建，池名缺失时抛出 `KeyNotFoundException`。 |
| `void Release(string key, GameObject instance)` | 查表后调用 Unity 的 `Release()`。池名缺失时抛出 `KeyNotFoundException`。 |
| `bool RemovePool(string key)` | 池存在且所有实例已归还时，移除记录、清理闲置实例并返回 `true`。池不存在或仍有实例在用时返回 `false`。 |
| `override void OnDispose()` | Hub 退出时调用。逐池清理闲置实例，再清空字典。 |
