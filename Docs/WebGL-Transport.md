# 使用 Bayou 作为 Transport（客户端 + 服务端）

项目已集成 **Bayou**（FishNet 官方 WebSocket 传输层），客户端和服务端都使用 Bayou，无需 UDP/Tugboat，也支持 WebGL 构建。

## 已集成内容

- **Bayou** 已放在 `Assets/FishNet/Runtime/Plugins/Bayou/`（来自 [FirstGearGames/Bayou](https://github.com/FirstGearGames/Bayou)）。
- 自实现的 WebSocket 传输（WebSocketClientTransport、WebSocketServerTransport、TransportLayerSetup、jslib）已移除。

## 服务端配置

1. 打开专用服务器场景（如 **ServerBootstrap**）。
2. 选中带 **NetworkManager** 的物体。
3. **移除 Tugboat**（若存在）：在 TransportManager 或同一物体上删除 Tugboat 组件。
4. **添加 Bayou**：Add Component → 搜索 **Bayou**（或 FishNet → Transport → Bayou），添加到同一物体。
5. 在 **TransportManager** 的 **Transport** 中指定为 **Bayou**。
6. 在 **Bayou** 组件上设置：
   - **Port**：监听端口（默认 7770，可用 7778 或命令行 `-port 7778`）。
   - **Maximum Clients**：最大连接数。
   - **Use WSS**：需要 HTTPS 时勾选并配置证书。
7. 保存场景。专用服务器构建会监听 WebSocket，Standalone/WebGL 客户端均可连接。

## 客户端配置

1. 打开客户端场景（如 **Lobby**）。
2. 选中带 **NetworkManager** 的物体。
3. **移除 Tugboat**（若存在），**添加 Bayou**，并在 **TransportManager** 的 **Transport** 中指定为 **Bayou**。
4. 在 **Bayou** 组件上设置：
    - **Client Address**：服务器地址（如 `127.0.0.1` 或服务器 IP）。
   - **Port**：与服务器一致（如 7778）。
   - **Use WSS**：与服务器一致（服务器用 WSS 则勾选）。
5. 保存场景。客户端进入 Lobby 后由 **DisableGraphicsOnServer** 自动调用 `ClientManager.StartConnection()` 连接服务器。

同一套 Bayou 配置既可用于 **Standalone** 也可用于 **WebGL** 构建；WebGL 会通过浏览器 WebSocket 连接。

## 专用服务器与客户端必须用同一场景（避免 SceneId 报错）

若出现 **"SceneId of xxx not found in SceneObjects"**，说明服务器和客户端加载的**场景不一致**，场景里的 NetworkObject 的 SceneId 对不上。

**正确做法：**

- **专用服务器构建**：在 Build Settings 里把 **Lobby** 设为**第一个场景**（不要用 ServerBootstrap 作为服务器入口）。
- **客户端构建 / Play**：同样以 **Lobby** 为入口场景。

这样服务器和客户端都加载 Lobby，LobbyManager 等场景物体的 SceneId 一致，FishNet 才能正确解析。  
Lobby 的 NetworkManager 上已挂 **DedicatedServerCommandLine**：在 UNITY_SERVER 构建里会启动服务端；在普通/WebGL 构建里该脚本不生效，由 DisableGraphicsOnServer 负责自动连客户端。

## 命令行端口（专用服务器）

`DedicatedServerCommandLine` 已支持从命令行设端口：  
`你的服务器.exe -port 7778`  
会调用 `Transport.SetPort(7778)`，对 Bayou 同样生效。若当前 Transport 是 Tugboat，仍会执行 IPv6/ReuseAddress 等 Tugboat 专用逻辑；若为 Bayou，则只设端口并启动。

## WebGL 中文不显示

WebGL 使用 Unity 内置字体时**不包含中文字形**，大厅「玩家数」「开始游戏」等会只显示数字或空白。解决：

1. 将支持中文的 `.ttf` 放到 **Assets/Game/Fonts/**（如 [Noto Sans SC](https://fonts.google.com/noto/specimen/Noto+Sans+SC)）。
2. Unity 菜单：**Game → Assign Chinese font to Lobby UI**，保存 Lobby、LobbyUI。
3. 重新打 WebGL 后即可正常显示中文。详见 **Assets/Game/Fonts/README.md**。

## 参考

- [FishNet Bayou 文档](https://fish-networking.gitbook.io/docs/fishnet-building-blocks/transports/bayou)
- [Bayou GitHub](https://github.com/FirstGearGames/Bayou/)
