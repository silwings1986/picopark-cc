# 专用服务器构建（无 Shader 报错）

## 问题

专用服务器在无 GPU 下运行，加载带 UI（Text、Canvas）的场景会触发：
- `Shader GUI/Text Shader is not supported on this GPU`
- `Microsoft Media Foundation video decoding... graphics device is Null`

## 解决：ServerBootstrap + LobbyUI 分离

让**服务器只加载不含 UI 的场景**，客户端再单独叠加加载大厅 UI。

### 1. 生成场景（只需做一次）

在 Unity 菜单执行：**Game → Create ServerBootstrap + LobbyUI (no shaders on Dedicated Server)**  
会生成：

- **ServerBootstrap**：仅 NetworkManager、LobbyManager、DedicatedServerCommandLine、LoadLobbyUIOnClient，**无 Canvas/Text/Camera**
- **LobbyUI**：仅 Canvas + 大厅 UI（人数、玩家列表、开始按钮），无 NetworkManager/LobbyManager

### 2. 构建设置（推荐：用 Lobby_Server 避免 Shader 报错）

**先生成无 UI 的服务器场景（只需做一次）：**

- Unity 菜单：**Game → Create Lobby_Server (Lobby without UI for Dedicated Server)**
- 会从 Lobby 复制并生成 **Lobby_Server.unity**，并删除其中的 **Canvas** 根物体，保存。专用服务器用此场景则不会加载 GUI/Text Shader。

**专用服务器 (Dedicated Server) 构建：**

- **File → Build Settings**（或 Build Profiles）→ 选 **Dedicated Server**
- 在 Scenes 中**只加入** **Lobby_Server**，并设为**第一个场景**
- Build 后运行：服务器加载 Lobby_Server（无 Canvas/Text），无 "GUI/Text Shader is not supported" 报错；与客户端 Lobby 的 SceneId 一致（Lobby_Server 由 Lobby 复制仅删 Canvas）

**客户端构建：**

- 在 Scenes 中把 **Lobby** 设为第一个场景，并加入 **LobbyUI** 等
- Build 后运行：进入 Lobby，自动连接服务器；可叠加加载 LobbyUI 显示大厅界面

### 3. 流程说明

- 服务器与客户端**都从 Lobby 场景启动**，保证场景物体 SceneId 一致。
- 服务器：加载 Lobby，DedicatedServerCommandLine 启动监听；无 GPU 时 DisableGraphicsOnServer 关闭 Canvas/Renderer。
- 客户端：加载 Lobby 后自动连接服务器，可叠加加载 LobbyUI；LobbyUI 通过 `LobbyManager.Instance` 找到 Lobby 里的 LobbyManager。

### 4. 改端口（解决“端口已被占用”）

端口在 **Transport** 上，不在 NetworkManager 根组件上：

1. 选中场景里的 **NetworkManager** 物体。
2. 在 Inspector 里找到 **Transport Manager (Script)**（和 Network Manager、Server Manager 等在同一物体上）。
3. 看 **Transport** 槽：若为 None，需要先添加 Transport：
   - **Add Component** → 搜索 **Tugboat** → 添加 **FishNet/Transport/Tugboat**。
   - 把刚加的 **Tugboat** 拖到 Transport Manager 的 **Transport** 槽里（或点圆点选当前物体上的 Tugboat）。
4. 展开 **Tugboat** 组件，在 **Port** 里改成其他端口（如 **7778**），保存场景。

专用服务器和客户端要用同一端口；客户端用默认地址时只需保证端口一致即可。

### 5. 若未用 Lobby_Server 仍报 "GUI/Text Shader is not supported on this GPU"

专用服务器无 GPU，若直接用 Lobby 作为服务器入口，场景里的 Canvas/Text 会在脚本执行前就触发 Shader 加载。**请改用 Lobby_Server**：菜单 **Game → Create Lobby_Server**，构建时把 **Lobby_Server** 设为第一个场景。

### 6. Media Foundation 提示

`Microsoft Media Foundation video decoding to texture disabled...` 是无显卡环境下的正常提示，可忽略，不影响联机逻辑。
