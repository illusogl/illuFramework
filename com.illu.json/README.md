# JsonManager

`JsonManager` 负责 JSON 和文件。游戏负责定义 `T` 的字段以及什么时候读写。用同一种序列化方式读写同一份存档。

## 类图

```mermaid
classDiagram
    class JsonManager {
        +Order int
        +SaveData(object data, string fileName, JsonType type)
        +LoadData(fileName, type) T
    }
    class JsonType {
        <<enumeration>>
        JsonUtlity
        LitJson
    }
    Singleton <|-- JsonManager
    GameCode ..> JsonManager : 读写游戏数据
    JsonManager ..> JsonType : 选择序列化方式
    JsonManager ..> JsonUtility : Unity JsonUtility
    JsonManager ..> JsonMapper : LitJson
    JsonManager ..> File : 读取和写入文件
```

## 时序图

```mermaid
sequenceDiagram
    participant G as 游戏代码
    participant J as JsonManager
    participant S as 选定的序列化器
    participant F as 文件系统

    G->>J: SaveData(data, fileName)
    J->>S: 将 data 转成 JSON
    S-->>J: JSON 字符串
    J->>F: 写入 persistentDataPath
    G->>J: LoadData(fileName)
    J->>F: 检查 StreamingAssets 下的同名 JSON
    alt 内置文件存在
        F-->>J: 使用内置文件
    else 查可写存档目录
        J->>F: 检查 persistentDataPath 下的同名 JSON
    end
    alt 找到文件
        J->>F: ReadAllText(path)
        F-->>J: JSON 字符串
        J->>S: 反序列化为 T
        S-->>J: 数据对象
        J-->>G: 读取结果
    else 两处都无文件
        J-->>G: new T()
    end
```

默认先读 `StreamingAssets`。如果想重新读取刚写入的存档，请为内置示例和用户存档使用不同文件名，避免同名时优先读到内置文件。
