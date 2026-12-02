# illuFramework 学习版

学习版按包、源码目录和文件名逐一对应。`ExampleCode/` 是代码风格参考。阅读入口是 Core 的 `ManagerHub`，它按 `Order` 驱动已登记的模块。依赖事件通知的模块在 EventBus 之后启动，资源加载先于音频启动。

按各包现有类图和接口约定阅读。学习版假定 Hub 已按顺序启动，场景组件与资产已配置，调用来自 Unity 主线程，传入的数据符合对应接口约定。源码注释按原文保留，其中对防御性行为的说明以正式源码为准。`Study/` 位于各 UPM 包之外，Unity 通过包目录编译正式源码。

| 模块 | 学习版 | 类图与时序 |
| --- | --- | --- |
| Core | [Runtime](com.illu.managerofmanagers/Runtime) · [Editor](com.illu.managerofmanagers/Editor) | [Core](../com.illu.managerofmanagers/README.md) |
| 格子背包 | [Runtime](com.illu.inventory/Runtime) | [方法清单](#格子背包) |
| 事件总线 | [EventBusManager.cs](com.illu.eventbus/Runtime/EventBusManager.cs) | [EventBus](../com.illu.eventbus/README.md) |
| 时间倍率 | [TimeScaleManager.cs](com.illu.timescale/TimeScaleManager.cs) | — |
| 资源加载 | [Runtime](com.illu.assetload/Runtime) | [AssetLoad](../com.illu.assetload/README.md) |
| 对象池 | [ObjectPoolManager.cs](com.illu.objectpool/Runtime/ObjectPoolManager.cs) | [Object Pool](../com.illu.objectpool/README.md) |
| JSON | [Runtime](com.illu.json/Runtime) · [LitJson](com.illu.json/Runtime/LitJson) | [JSON](../com.illu.json/README.md) |
| 输入 | [InputManager.cs](com.illu.input/Runtime/InputManager.cs) | [Input](../com.illu.input/README.md) |
| 音频 | [Runtime](com.illu.audio/Runtime) | [Audio](../com.illu.audio/README.md) |
| UI | [Runtime](com.illu.ui/Runtime) | [UI](../com.illu.ui/README.md) |
| 相机 | [Runtime](com.illu.camera/Runtime) | [Camera](../com.illu.camera/README.md) |

方法表按声明类型列出。构造函数创建所属类型的实例。显式接口实现通过其接口调用，因此单独标明。

## Core

`ManagerHub` 持有 Manager 列表，`Singleton<T>` 持有延迟创建的实例，`MonoSingleton<T>` 持有场景组件引用。启动时登记和排序，每帧按顺序调度，退出时逆序释放。

| 所属类型与访问级别 | 方法 | 逻辑与结果 |
| --- | --- | --- |
| `IManager` · `public` | `void OnInit()` | 约定启动时初始化。 |
| `IManager` · `public` | `void OnTick(float dt)` | 约定接收本帧更新。 |
| `IManager` · `public` | `void OnLateTick(float dt)` | 约定接收本帧晚更新。 |
| `IManager` · `public` | `void OnDispose()` | 约定退出时释放。 |
| `Singleton<T>` · `protected` | `Singleton()` | 为普通 C# Manager 提供基类构造函数，首次读取 `Instance` 时创建具体实例。 |
| `Singleton<T>` · `public` | `static void ResetInstance()` | 释放已创建的实例，替换延迟创建器。 |
| `MonoSingleton<T>` · `public` | `static T Ensure(string goName = null)` | 依次尝试已有实例、场景组件，再创建并返回新组件。 |
| `MonoSingleton<T>` · `protected` | `virtual void Awake()` | 设置单例引用，再调用 `OnSingletonAwake()`。 |
| `MonoSingleton<T>` · `protected` | `virtual void OnSingletonAwake()` | 提供单例确立后的扩展点。 |
| `MonoSingleton<T>` · `protected` | `virtual void OnDestroy()` | 销毁的是当前单例时清除引用。 |
| `Singleton<T>`、`MonoSingleton<T>` · `public` | `void SetActive(bool active)` | 状态变化时更新 `IsActive`，按新状态触发激活或失活回调。 |
| `Singleton<T>`、`MonoSingleton<T>` · `protected` | `virtual void OnActivate()` · `virtual void OnDeactivate()` | 分别提供激活、失活时的扩展点。 |
| `Singleton<T>`、`MonoSingleton<T>` · `public` | `virtual void OnInit()` · `virtual void OnTick(float dt)` · `virtual void OnLateTick(float dt)` · `virtual void OnDispose()` | 实现 `IManager` 的四个扩展点，默认方法体为空。 |
| `ManagerHub` · `protected` | `abstract void RegisterManagers()` | 游戏的 Hub 子类用它决定登记哪些 Manager。 |
| `ManagerHub` · `protected` | `void Register(IManager manager)` | 将 Manager 放入待排序的列表。 |
| `ManagerHub` · `protected` | `override void OnSingletonAwake()` | 保留 Hub 对象供跨场景使用。 |
| `ManagerHub` · `protected` | `virtual void Start()` | 调用登记入口，按 `Order` 排序后依次初始化。 |
| `ManagerHub` · `protected` | `override void OnDestroy()` | 逆序释放 Manager，清空列表，交给基类清理单例引用。 |
| `EditorProbe` · `public` | `static void Ping()` | 在控制台输出 Unity 编辑器当前选中资源的路径。 |

## 事件总线

`EventBusManager` 持有唯一的订阅字典。全局事件用类型找回调，实例通知用各自的 `EventTopic<TEvent>` 找回调。完整方法签名见包的调用规则。 [EventBus 调用规则](../com.illu.eventbus/README.md#调用规则)

## 资源加载

`AssetLoadManager` 记录已提交的异步操作、当前批次和同步场景目标。`ResourceLoadBatch` 持有路径数组、结果槽与正在等待的 Unity 请求。Hub 的帧更新逐项推进批次。

| 所属类型与访问级别 | 方法 | 逻辑与结果 |
| --- | --- | --- |
| `AssetLoadManager` · `public` | `override void OnInit()` | 接收 Unity 的 `sceneLoaded`，通过 EventBus 派发，再按索引和模式确认同步场景完成。 |
| `AssetLoadManager` · `public` | `override void OnTick(float dt)` | 移除完成的操作，推进并清理已结算批次。 |
| `AssetLoadManager` · `public` | `override void OnDispose()` | 取消事件订阅，标记正在运行的批次为取消，再清理跟踪记录。 |
| `AssetLoadManager` · `public` | `T LoadResource<T>(string path)` | 同步返回指定类型资源。Unity 查不到时结果为 `null`。 |
| `AssetLoadManager` · `public` | `ResourceRequest LoadResourceAsync<T>(string path)` | 发出并登记异步资源请求，返回 Unity 句柄。 |
| `AssetLoadManager` · `public` | `ResourceLoadBatch LoadResourceBatchAsync<T>(IReadOnlyList<string> paths)` | 当前批次进行中时返回 `null`。空闲时复制路径并返回下一批任务。 |
| `AssetLoadManager` · `public` | `bool LoadScene(int buildIndex, LoadSceneMode mode = LoadSceneMode.Single)` | 有在途任务时返回 `false`。否则记录目标、发出同步场景加载并返回 `true`。 |
| `AssetLoadManager` · `public` | `AsyncOperation LoadSceneAsync(int buildIndex, LoadSceneMode mode = LoadSceneMode.Single)` | 已有场景在加载时返回 `null`。否则提交、登记并返回异步场景操作。 |
| `ResourceLoadBatch` · `internal` | `ResourceLoadBatch(string[] paths, Type assetType)` | 保存路径快照与资源类型，创建同长度的只读结果视图。 |
| `ResourceLoadBatch` · `internal` | `void Advance()` | 等本项完成后填结果、统计缺项，再提交下一项。 |
| `ResourceLoadBatch` · `internal` | `void StopScheduling()` | 未完成时标记取消，结束协程等待并保留已结算的位置。 |

## 对象池

`ObjectPoolManager` 持有一个 `Dictionary<string, ObjectPool>`。键是业务选择的池名，值是 Unity 的 `ObjectPool<GameObject>`。

| 所属类型与访问级别 | 方法 | 逻辑与结果 |
| --- | --- | --- |
| `ObjectPoolManager` · `public` | `void RegisterPool(string key, ObjectPool<GameObject> pool)` | 将 Unity 原生池存入字典。 |
| `ObjectPoolManager` · `public` | `GameObject Get(string key)` | 按名字取出池并调用 Unity 的借出方法，返回复用或新建的实例。 |
| `ObjectPoolManager` · `public` | `void Release(string key, GameObject instance)` | 找回原池，把实例交给 Unity 归还。 |
| `ObjectPoolManager` · `public` | `bool RemovePool(string key)` | 池存在且所有实例已归还时，移除记录，清理闲置实例并返回 `true`。其他情况返回 `false`。 |
| `ObjectPoolManager` · `public` | `override void OnDispose()` | Hub 退出时逐池清理闲置实例，再清空字典。 |

## JSON

`JsonManager` 根据 `JsonType` 选用 `JsonUtility` 或 LitJson。文件名由调用方提供，路径由 Unity 的存档目录拼出。LitJson 由 `Lexer` 切分文本，`JsonReader` 读取记号，`JsonMapper` 把记号与对象互相转换，`JsonWriter` 输出文本。

| 所属类型与访问级别 | 方法 | 逻辑与结果 |
| --- | --- | --- |
| `JsonManager` · `public` | `void SaveData(object data, string fileName, JsonType type = JsonType.LitJson)` | 选择序列化方式，把 JSON 写到持久化目录。 |
| `JsonManager` · `public` | `T LoadData<T>(string fileName, JsonType type = JsonType.LitJson)` | 优先查 `StreamingAssets`，再查持久化目录。都缺失时返回 `new T()`，否则反序列化。 |

### LitJson 对象访问与转换

| 所属类型与访问级别 | 方法 | 逻辑与结果 |
| --- | --- | --- |
| `JsonMapper` · `public` | `static string ToJson(object obj)` · `static void ToJson(object obj, JsonWriter writer)` | 第一种通过内置 Writer 导出字符串，第二种写入调用方提供的 Writer。 |
| `JsonMapper` · `public` | `static JsonData ToObject(JsonReader reader)` · `ToObject(TextReader reader)` · `ToObject(string json)` | 三个重载从各自输入读取 JSON，并生成 `JsonData` 树。 |
| `JsonMapper` · `public` | `static T ToObject<T>(JsonReader reader)` · `ToObject<T>(TextReader reader)` · `ToObject<T>(string json)` | 三个重载按 `T` 的数组、成员或转换规则还原对象。 |
| `JsonMapper` · `public` | `static object ToObject(string json, Type ConvertType)` | 读取字符串，用运行时传入的类型还原对象。 |
| `JsonMapper` · `public` | `static IJsonWrapper ToWrapper(WrapperFactory factory, JsonReader reader)` · `ToWrapper(WrapperFactory factory, string json)` | 用 `factory` 创建节点并将其填成解析结果。 |
| `JsonMapper` · `public` | `static void RegisterExporter<T>(ExporterFunc<T> exporter)` · `static void RegisterImporter<TJson, TValue>(ImporterFunc<TJson, TValue> importer)` | 按类型登记自定义导出器，或按来源与目标类型登记导入器。 |
| `JsonMapper` · `public` | `static void UnregisterExporters()` · `static void UnregisterImporters()` | 分别清空自定义导出和导入映射。 |
| `JsonData` · `public` | `JsonData()` · `JsonData(bool boolean)` · `JsonData(double number)` · `JsonData(int number)` · `JsonData(long number)` · `JsonData(string str)` · `JsonData(object obj)` | 创建空节点、具体标量节点或按 `obj` 的实际类型创建节点。 |
| `JsonData` · `public` | `static implicit operator JsonData(Boolean data / Double data / Int32 data / Int64 data / String data)` | 各重载调用对应构造函数，把标量包装成节点。 |
| `JsonData` · `public` | `static explicit operator Boolean / Double / Int32 / Int64 / String (JsonData data)` | 返回节点对应的标量。两个整数重载按实际整数类型选择字段和转换方式。 |
| `JsonData` · `public` | `bool ContainsKey(string key)` · `int Add(object value)` · `bool Remove(object obj)` · `void Clear()` | 查对象键，追加数组元素并返回索引，移除对象键或数组元素并返回结果，或清空集合。 |
| `JsonData` · `public` | `bool Equals(JsonData x)` | 按当前节点类型比较，`Int32` 与 `Int64` 可跨类型比较整数值。 |
| `JsonData` · `public` | `JsonType GetJsonType()` · `void SetJsonType(JsonType type)` | 读取当前类型，或切换类型并准备对应的存储。 |
| `JsonData` · `public` | `string ToJson()` · `void ToJson(JsonWriter writer)` · `override string ToString()` | 缓存并返回 JSON 文本，写入外部 Writer，或为当前类型生成可读字符串。 |
| `IJsonWrapper`、`JsonMockWrapper` · `public` | `bool GetBoolean()` · `double GetDouble()` · `int GetInt()` · `JsonType GetJsonType()` · `long GetLong()` · `string GetString()` | 约定按类型读取节点值。`JsonMockWrapper` 返回占位值。`JsonData` 的显式读取方法返回对应字段，`GetJsonType()` 直接使用公开方法。 |
| `IJsonWrapper`、`JsonMockWrapper` · `public` | `void SetBoolean(bool val)` · `void SetDouble(double val)` · `void SetInt(int val)` · `void SetJsonType(JsonType type)` · `void SetLong(long val)` · `void SetString(string val)` | 约定设置类型和值。`JsonMockWrapper` 接收调用。`JsonData` 的显式设置方法更新类型和值并清 JSON 缓存，`SetJsonType()` 直接使用公开方法。 |
| `IJsonWrapper`、`JsonMockWrapper` · `public` | `string ToJson()` · `void ToJson(JsonWriter writer)` | 约定生成文本或写入 Writer。`JsonMockWrapper` 分别返回空串或结束调用，`JsonData` 的显式实现转交同名公开方法。 |
| `OrderedDictionaryEnumerator` · `public` | `OrderedDictionaryEnumerator(IEnumerator<KeyValuePair<string, JsonData>> enumerator)` · `bool MoveNext()` · `void Reset()` | 包装有序键值枚举器，移动时返回是否还有项，重置时回到枚举起点。 |

### LitJson 文本读写

| 所属类型与访问级别 | 方法 | 逻辑与结果 |
| --- | --- | --- |
| `JsonReader` · `public` | `JsonReader(string json_text)` · `JsonReader(TextReader reader)` | 从内存字符串或外部文本读取器建立语法解析状态。 |
| `JsonReader` · `public` | `bool Read()` · `void Close()` | 推进到下一记号并返回能否继续。关闭时结束输入，按读取器所有权清理引用。 |
| `JsonWriter` · `public` | `JsonWriter()` · `JsonWriter(StringBuilder sb)` · `JsonWriter(TextWriter writer)` | 初始化输出状态，选择内部缓冲区、外部字符串缓冲区或文本写入器。 |
| `JsonWriter` · `public` | `override string ToString()` · `void Reset()` | 读取内部输出，或重置写入状态和内部缓冲区。 |
| `JsonWriter` · `public` | `void Write(bool boolean / decimal number / double number / float number / int number / long number / string str / ulong number)` | 各重载按 JSON 格式写一个值并完成本次值的写入。字符串重载写出转义文本或 `null`。 |
| `JsonWriter` · `public` | `void WriteArrayStart()` · `void WriteArrayEnd()` | 写数组边界，入栈或退出数组上下文。 |
| `JsonWriter` · `public` | `void WriteObjectStart()` · `void WriteObjectEnd()` | 写对象边界，入栈或退出对象上下文。 |
| `JsonWriter` · `public` | `void WritePropertyName(string property_name)` | 按大小写与缩进设置写属性键，切换到等待属性值的状态。 |
| `Lexer` · `public` | `Lexer(TextReader reader)` · `bool NextToken()` | 保存文本输入，按词法状态机推进并报告是否得到下一个记号。 |
| `JsonException` · `public` | `JsonException()` · `JsonException(string message)` · `JsonException(string message, Exception inner_exception)` | 创建默认异常，或附上错误消息及原始异常。 |
| `JsonException` · `internal` | `JsonException(ParserToken token)` · `JsonException(ParserToken token, Exception inner_exception)` · `JsonException(int c)` · `JsonException(int c, Exception inner_exception)` | 用出错记号或字符生成异常消息，可附带原始异常。 |
| `Netstandard15Polyfill` · `internal` | `static Type GetInterface(this Type type, string name)` · `static bool IsClass(this Type type)` · `static bool IsEnum(this Type type)` | `NETSTANDARD1_5` 下为旧反射接口提供接口查找、类判断和枚举判断。 |

`JsonData` 通过 `IList` 操作数组，通过 `IDictionary` 和 `IOrderedDictionary` 操作对象并保留键的顺序。`JsonMockWrapper` 实现相同接口，供 `JsonMapper` 推进读取器时消费被跳过的值。

### LitJson 集合接口

| 所属类型与访问级别 | 方法 | 逻辑与结果 |
| --- | --- | --- |
| `JsonData` · 显式实现 `ICollection`、`IEnumerable` | `void CopyTo(Array array, int index)` · `IEnumerator GetEnumerator()` | 将集合复制到目标位置，或返回当前集合的枚举器。 |
| `JsonData` · 显式实现 `IList` | `int Add(object value)` · `void Insert(int index, object value)` · `void Clear()` · `void Remove(object value)` · `void RemoveAt(int index)` | 追加、插入、清空或移除数组元素，并清 JSON 缓存。追加返回索引。 |
| `JsonData` · 显式实现 `IList` | `bool Contains(object value)` · `int IndexOf(object value)` | 查询元素是否存在或所在索引。 |
| `JsonData` · 显式实现 `IDictionary` | `void Add(object key, object value)` · `void Clear()` · `void Remove(object key)` | 更新对象的键值表和有序条目，并清 JSON 缓存。 |
| `JsonData` · 显式实现 `IDictionary` | `bool Contains(object key)` · `IDictionaryEnumerator GetEnumerator()` | 查询对象键，或转到有序字典的枚举入口。 |
| `JsonData` · 显式实现 `IOrderedDictionary` | `IDictionaryEnumerator GetEnumerator()` · `void Insert(int idx, object key, object value)` · `void RemoveAt(int idx)` | 枚举条目，按指定位置登记或删除键值。 |
| `JsonMockWrapper` · 显式实现 `ICollection`、`IEnumerable` | `void CopyTo(Array array, int index)` · `IEnumerator GetEnumerator()` | 复制调用直接结束，枚举返回 `null`。 |
| `JsonMockWrapper` · 显式实现 `IList` | `int Add(object value)` · `void Insert(int index, object value)` · `void Clear()` · `void Remove(object value)` · `void RemoveAt(int index)` · `bool Contains(object value)` · `int IndexOf(object value)` | 接收对列表的操作。追加和查询索引返回占位值，存在性查询返回 `false`。 |
| `JsonMockWrapper` · 显式实现 `IDictionary` | `void Add(object k, object v)` · `void Clear()` · `void Remove(object key)` · `bool Contains(object key)` · `IDictionaryEnumerator GetEnumerator()` | 接收键值操作，存在性查询返回 `false`，枚举返回 `null`。 |
| `JsonMockWrapper` · 显式实现 `IOrderedDictionary` | `IDictionaryEnumerator GetEnumerator()` · `void Insert(int i, object k, object v)` · `void RemoveAt(int i)` | 枚举返回 `null`，接受插入和删除调用。 |

## 输入

`InputManager` 管理一个玩法动作组。按钮订阅记录待发次数，连续值订阅记录上次值。切换方案、关闭玩法或修改绑定时清理旧输入，并通过版本号结束当前派发。

| 所属类型与访问级别 | 方法 | 逻辑与结果 |
| --- | --- | --- |
| `InputManager` · `public` | `InputManager(InputActionAsset asset, string mapName = "Gameplay", int order = 16)` | 保存专用资产，定位动作组并设置 Hub 顺序。 |
| `InputManager` · 显式实现 `IManager` | `void OnInit()` | 关停玩法动作组，清除上轮的方案和覆盖。 |
| `InputManager` · 显式实现 `IManager` | `void OnTick(float dt)` | 移除已解绑订阅。玩法启用时按添加顺序派发，版本变化时结束本轮。 |
| `InputManager` · 显式实现 `IManager` | `void OnLateTick(float dt)` | 提供 Hub 的晚更新入口，方法体为空。 |
| `InputManager` · 显式实现 `IManager` | `void OnDispose()` | 停用玩法，取消改绑，逐个解绑并清空列表。 |
| `InputManager` · `public` | `void SetGameplayEnabled(bool enabled)` | 启用或停用玩法。改绑期间保持暂停，停用时清理待发输入。 |
| `InputManager` · `public` | `bool SetControlScheme(string schemeName)` | 根据方案换绑定组，重置旧输入，成功返回 `true`。 |
| `InputManager` · `public` | `IDisposable SubscribeButton(InputActionReference reference, Action handler)` | 建立按钮订阅，返回可释放句柄。 |
| `InputManager` · `public` | `IDisposable SubscribeValue<T>(InputActionReference reference, Action<T> handler)` | 建立连续值订阅，返回可释放句柄。 |
| `InputManager.BindingSlot` · `internal` | `BindingSlot(InputBinding binding, string displayName)` | 保存绑定 ID、组合分量名和按键显示名。 |
| `InputManager` · `public` | `IReadOnlyList<BindingSlot> GetBindings(InputActionReference reference, string schemeName)` | 筛出方案下普通绑定和组合分量，返回供 UI 显示的列表。 |
| `InputManager` · `public` | `bool BeginRebind(InputActionReference reference, Guid bindingId, Action<bool> finished)` | 玩法暂停且改绑空闲时定位绑定并启动监听。应用回调传 `true`，取消传 `false`，玩法仍暂停。 |
| `InputManager` · `public` | `void CancelRebind()` | 取消现有监听，交给同一条回调收尾。 |
| `InputManager` · `public` | `bool ResetBinding(InputActionReference reference, Guid bindingId)` | 定位绑定并移除覆盖，重置订阅状态，成功返回 `true`。 |
| `InputManager` · `public` | `string SaveBindingOverrides()` | 导出当前动作组的覆盖 JSON。 |
| `InputManager` · `public` | `bool LoadBindingOverrides(string json)` | 加载有效覆盖 JSON，空内容时恢复默认，再重置订阅。 |
| `InputManager.Subscription` · `public` | `abstract void Tick()` · `abstract void Reset()` · `abstract void Dispose()` | 约定派发、重置和解绑入口。 |
| `InputManager.ButtonSubscription` · `public` | `ButtonSubscription(InputAction action, Action handler)` | 保存回调并订阅 Unity 的 `performed`，收到动作时累计次数。 |
| `InputManager.ButtonSubscription` · `public` | `override void Tick()` · `override void Reset()` · `override void Dispose()` | 逐次派发、清空待发次数、或标记解绑并移除 Unity 回调。 |
| `InputManager.ValueSubscription<T>` · `public` | `ValueSubscription(InputAction action, Action<T> handler)` | 保存待采样动作和业务回调。 |
| `InputManager.ValueSubscription<T>` · `public` | `override void Tick()` · `override void Reset()` · `override void Dispose()` | 采样并发布变化、发布回到默认值的变化，或标记停止通知。 |

## 音频

`AudioManager` 持有 BGM、UI 播放器与 12 路战斗声部。音频库按分组和键查素材。默认库加载中保存最新 BGM 请求，换曲时先完成旧曲淡出，再开始新曲淡入。

| 所属类型与访问级别 | 方法 | 逻辑与结果 |
| --- | --- | --- |
| `AudioManager` · `public` | `override void OnInit()` | 创建跨场景根对象和各类播放器，初始化声部池。 |
| `AudioManager` · `public` | `override void OnTick(float dt)` | 用帧时间推进淡入或淡出。淡出到零时按待播曲目决定切歌或停播。 |
| `AudioManager` · `public` | `override void OnDispose()` | 停止池内音效，销毁根对象并清理资源请求、播放器和曲目状态。 |
| `AudioManager` · `public` | `ResourceRequest LoadDefaultLibraryAsync()` | 复用在途请求或提交默认库加载，完成后安装音频库。已有库时返回 `null`。 |
| `AudioManager` · `public` | `void SetLibrary(AudioLibrary library)` | 解除旧请求的订阅并设置库，库就绪后消费暂存 BGM。 |
| `AudioManager` · `public` | `void PlayBgm(string name, float fade = 0.6f)` | 加载中暂存曲目，空闲时淡入，已有其他曲目时先淡出。 |
| `AudioManager` · `public` | `void StopBgm(float fade = 0.6f)` | 取消暂存和待播曲目，当前曲目淡出后停止。 |
| `AudioManager` · `public` | `void PlaySfx(string group, string name, float volume = 1f)` · `void PlaySfxAt(Vector3 position, string group, string name, float volume = 1f)` | 复用池内声部播放 2D 音效或指定位置的 3D 音效。池满时复用最早开始的一路。 |
| `AudioManager` · `public` | `void PlaySfxOn(AudioSource source, string group, string name, float volume = 1f)` | 在调用方持有的播放器上叠加音效。 |
| `AudioManager` · `public` | `void PlayUi(string name, float volume = 1f)` · `void StopAllSfx()` | 在 UI 播放器播放一次音效，或停止池内所有战斗音效。 |
| `AudioManager` · `public` | `void SetChannelVolume(AudioChannel channel, float volume)` · `float GetChannelVolume(AudioChannel channel)` | 设置或读取通道音量。BGM 立即应用到当前淡变，UI 和 SFX 在下次播放时使用新值。 |
| `AudioLibrary` · `public` | `void Validate()` | 独立的配置诊断入口，检查重复组名、重复或空键，以及缺失的 Clip。 |
| `AudioLibrary` · `public` | `bool TryGet(string groupId, string key, out AudioClip clip)` | 按 ID 和键查素材，可用时返回 `true` 并得到 Clip。 |
| `AudioLibrary` · `public` | `void Register(string groupId, string key, AudioClip clip)` | 补建分组并追加素材，已有同键时更换对应 Clip。 |

## UI

`UIManager` 保存跨场景 Canvas 和按类型索引的面板。每个 `BasePanel` 持有自己的 CanvasGroup，淡出完成时通过回调让 Manager 删除实例和记录。

| 所属类型与访问级别 | 方法 | 逻辑与结果 |
| --- | --- | --- |
| `UIManager` · `public` | `override void OnInit()` | 查找名为 `Canvas` 的根对象并跨场景保留。 |
| `UIManager` · `public` | `T ShowPanel<T>()` | 优先返回已登记实例，否则按类型名加载预制体，挂到 Canvas 并触发淡入。 |
| `UIManager` · `public` | `void HidePanel<T>(bool isFade = true)` | 对现有面板选择淡出后销毁或立即销毁，并移除记录。 |
| `UIManager` · `public` | `T GetPanel<T>()` | 返回该类型的现有面板，缺失时返回 `null`。 |
| `BasePanel` · `protected` | `virtual void Awake()` | 取得现有的 CanvasGroup，缺少时添加。 |
| `BasePanel` · `protected` | `virtual void Start()` · `virtual void Update()` | 启动调用 `Init()`，逐帧推进透明度，淡出到零时通过 EventBus 通知一次。 |
| `BasePanel` · `protected` | `virtual void OnDestroy()` | 销毁时撤销尚未发出的淡出通知。 |
| `BasePanel` · `public` | `abstract void Init()` | 由具体面板实现初始化。 |
| `BasePanel` · `public` | `virtual void ShowMe()` · `virtual void HideMe(UnityAction ua)` | 分别从透明或不透明开始渐变，隐藏时保存完成回调。 |

## 相机

`CameraRig` 提供 Brain、机位表和默认机位。Manager 记住最新的常用机位、临时机位及优先级备份。Timeline 由 Director 驱动，停止后等播放图退出，再通知句柄持有者。

| 所属类型与访问级别 | 方法 | 逻辑与结果 |
| --- | --- | --- |
| `CameraManager` · `public` | `override void OnInit()` | 保留 Hub 的初始化入口，场景配置在 `BindRig()` 时接入。 |
| `CameraManager` · `public` | `override void OnTick(float dt)` | 推进镜头选择、失效机位的切换和演出收尾。 |
| `CameraManager` · `public` | `override void OnDispose()` | 解除场景绑定、恢复机位优先级、停止并结束当前演出。 |
| `CameraManager` · `public` | `RigBinding BindRig(CameraRig rig)` | 建表并选默认机位，订阅相机组停用事件，返回绑定句柄。 |
| `CameraManager` · `public` | `bool SwitchTo(string cameraId)` | 记录有效的常用机位 ID，按临时机位是否在用刷新选择，成功返回 `true`。 |
| `CameraManager` · `public` | `TemporaryCameraHandle UseTemporaryCamera(string cameraId)` | 临时席位空闲且机位可用时提高优先级，返回归还句柄。 |
| `CameraManager` · `public` | `SequenceHandle PlayTimeline(PlayableDirector director)` | 绑定有效且演出空闲时登记句柄，从头播放，返回本次演出的句柄。 |
| `RigBinding` · `internal` | `RigBinding(Action<RigBinding> release)` · `void Detach()` | 创建绑定的归还凭据，或清除其回调使凭据失效。 |
| `RigBinding` · `public` | `void Dispose()` | 触发有效句柄的归还回调，解绑相机组。 |
| `TemporaryCameraHandle` · `internal` | `TemporaryCameraHandle(string cameraId, Action<TemporaryCameraHandle> release)` · `void Detach()` | 保存临时机位和归还回调，或清除回调使句柄失效。 |
| `TemporaryCameraHandle` · `public` | `void Dispose()` | 归还有效借用，按最新常用机位恢复镜头。 |
| `SequenceHandle` · `internal` | `SequenceHandle(PlayableDirector director, Action<SequenceHandle> stop)` · `void Complete()` | 保存 Director 和回调，或清理引用、标记完成并发出 `Ended`。 |
| `SequenceHandle` · `public` | `void Stop()` | 请求结束本次有效播放，等待 Manager 完成收尾。 |

## 格子背包

`Inventory` 持有两本字典和二维格子数组。两本字典分别按物品种类编号保存堆叠列表，按实例 UUID 保存装备。多格物品占用的格子都引用同一个条目。条目记录数量、占用的行数和列数，以及左上角坐标。

| 所属类型与访问级别 | 方法 | 逻辑与结果 |
| --- | --- | --- |
| `Inventory` · `public` | `Inventory(int rows, int columns)` | 创建指定行列数的空背包。 |
| `Inventory` · `public` | `bool TryAdd(string itemId, int quantity, int rowSpan, int columnSpan)` | 已有同种物品且行数、列数分别一致时增加数量。首次加入时找连续空位，登记字典并填满占用区域。 |
| `Inventory` · `public` | `bool TryAdd(string itemId, int quantity, int rowSpan, int columnSpan, int row, int column)` | 指定的整块区域空闲时，在该位置创建新堆。 |
| `Inventory` · `public` | `bool TryAdd(IInventoryItemInstance item)` | UUID 可用且找到连续空位时登记装备实例并填格。 |
| `Inventory` · `public` | `bool TryAdd(IInventoryItemInstance item, int row, int column)` | UUID 可用且指定的整块区域空闲时登记装备实例并填格。 |
| `Inventory` · `public` | `bool TryRemove(string itemId, int quantity)` | 先查同种物品的总数量。足够时按格子从上到下、从左到右扣除，扣空的堆腾出整块区域。 |
| `Inventory` · `public` | `bool TryRemove(Guid instanceId)` | 按 UUID 找到装备后从字典移除，并清空其占用区域。 |
| `Inventory` · `public` | `bool TryRemove(int row, int column, int quantity = 1)` | 从该格找到条目。堆叠按指定数量扣除，装备在数量为 1 时取出。 |
| `Inventory` · `public` | `bool TryFind(string itemId, out IReadOnlyList<InventoryEntry> entries)` | 按区分大小写的物品种类编号返回所有堆叠的条目。 |
| `Inventory` · `public` | `bool TryFind(Guid instanceId, out InventoryEntry entry)` | 按 UUID 查找那一件装备的条目。 |
| `Inventory` · `public` | `bool TryGetSlot(int row, int column, out InventoryEntry entry)` | 读取指定格子。占用格返回对应条目，空格返回 `false`。 |
| `Inventory` · `public` | `bool TrySort(Comparison<InventoryEntry> comparison)` | 在临时数据中合并同种同尺寸的堆，再按合并后的数量等规则排序。全部摆得下才更新各堆的数量、坐标和正式格子。 |
| `Inventory` · `public` | `bool TryOrganize(Comparison<InventoryEntry> comparison)` | 调用 `TrySort` 合并并排序，返回摆放结果。 |
| `InventoryEntry` · `internal` | `InventoryEntry(string itemId, int quantity, int rowSpan, int columnSpan, int row, int column, IInventoryItemInstance instance)` | 记录物品编号、数量和占位信息。装备条目同时记录实例和 UUID。 |

Unity 6000.6.0f1 导入包并通过正式源码的 13 组检查。正式源码和学习版在 .NET 中均通过 10 组核心检查，包括长方形占位、定点放入和取出，以及 1,000 次随机增删和排序后核对字典与格子。实测同种物品分两堆计数，按格取出只扣指定堆，同种同尺寸的堆在排序时合并。排序排布失败时，各堆数量和占位继续按原布局读取。

## 实测记录

对象池在临时 Unity 6000.6.0f1 工程中通过正式版 6 项、学习版 4 项 Play Mode 测试。两版均验证了同名池复用、不同池独立、池满销毁、全部归还后移除及 Hub 退出时清理闲置实例。正式版另验证了重复及无效登记的处理，以及单个池的销毁回调报错后仍会清理其他池。

EventBus 接入后，在临时 Unity 6000.6.0f1 项目里分别导入正式源码和学习版，两套代码各通过 6 项 Play Mode 测试。测试覆盖主题隔离、同步场景就绪、音频库异步完成及替换、输入派发及改键取消、相机组解绑及 Timeline 停止、UI 淡出一次性通知。正式源码还通过了 Hub 登记与逆序释放的检查。

此前，各模块的正式源码和学习版各通过 7 项 Play Mode 用例。

| 模块 | 观察结果 |
| --- | --- |
| Core | 初始化、更新、晚更新按 `Order` 升序执行，销毁时逆序释放并清空 Hub 单例引用。 |
| 资源加载 | 一次推进一批资源。缺项保留原位置，整批进度到 1。释放时取消在途批次。 |
| JSON | LitJson 和 JsonUtility 都能写回并读出字段与数组，缺少存档时返回默认对象。 |
| 输入 | 只列出指定方案的绑定。玩法开启时拒绝改绑，取消时回调 `false`，玩法仍暂停。覆盖可导出再读入。 |
| 音频 | 同键登记后使用新 Clip，创建 12 路声部。通道音量为 0.6 时，BGM 淡入到一半的实际播放器音量为 0.3。 |
| UI | 淡入从透明到不透明，淡出到透明时调用隐藏回调。 |
| 相机 | 临时镜头归还后接到最新的常用机位。提前停止演出后等播放图退出，再发出一次结束通知。 |
