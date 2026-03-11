# WebGL 中文显示

大厅 UI（玩家数、开始游戏等）在 **WebGL** 下若使用 Unity 内置字体，**中文会不显示**（仅数字/英文可见）。

## 解决步骤

1. **放入支持中文的字体**
   - 下载一个支持中文的 `.ttf`（例如 [Noto Sans SC](https://fonts.google.com/noto/specimen/Noto+Sans+SC)），将 `.ttf` 放到本目录 `Assets/Game/Fonts/` 下。
   - 或使用系统里已有的中文字体（如 `C:\Windows\Fonts\msyh.ttc` 等），复制到本目录。

2. **入口按钮是 TextMeshPro 时（中文显示为 □ 或报 LiberationSans 缺字）**
   - 菜单 **Window → TextMeshPro → Font Asset Creator**
   - **Source Font File** 选本目录下的中文字体（如 Noto Sans SC 的 .ttf）
   - **Character Set** 选 **Custom Characters**，在文本框里填入：`作为Host启动客户端连接`（或运行一次 Game → Assign Chinese font 后把按钮上显示的字符都 paste 进去）
   - 点 **Generate Font Atlas**，再 **Save** 到本目录（如 `NotoSansSC SDF.asset`）
   - 再执行 **Game → Assign Chinese font to Lobby UI**，脚本会为该目录下 TMP Font Asset 指定给入口两个按钮

3. **在 Unity 里批量指定字体**
   - 菜单：**Game → Assign Chinese font to Lobby UI**
   - 会打开 Lobby 场景，为 **Legacy UI Text** 指定本目录 .ttf，为 **TextMeshPro** 入口按钮指定本目录下的 TMP Font Asset（若有）。
   - 若有多个 `.ttf`，会使用第一个找到的；建议只放一个中文字体。

4. **保存场景并重新打 WebGL**
   - 保存 Lobby、LobbyUI 后重新 Build WebGL，浏览器里中文即可正常显示。
