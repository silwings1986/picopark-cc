#!/usr/bin/env python3
# Lobby 入口 UI 设置：通过 Unity Skills 在 Lobby 场景创建 EntryPanel、Host/Client 按钮并绑定 LobbyEntryUI。
# 运行前：Unity 打开项目，Window > UnitySkills > Start Server；在项目根目录执行: python scripts/lobby_entry_ui_setup.py
import sys
import os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', '.cursor', 'skills', 'unity-skills', 'scripts'))
from unity_skills import UnitySkills

# Windows 建议用 127.0.0.1 避免 localhost 解析问题
client = UnitySkills(url="http://127.0.0.1:8091")

def main():
    scene_path = "Assets/Game/Scenes/Lobby.unity"

    # 1) 加载 Lobby 场景
    r = client.call("scene_load", scenePath=scene_path, additive=False)
    if not r.get("success"):
        print("scene_load 失败:", r.get("error", r))
        return 1
    print("Lobby 场景已加载")

    # 2) 查找或创建 EntryPanel
    r = client.call("gameobject_find", name="EntryPanel", limit=1)
    objs = r.get("objects") or r.get("list") or []
    if not r.get("success") or not objs:
        r = client.call("ui_create_panel", name="EntryPanel", parent="Canvas", r=0.2, g=0.2, b=0.25, a=0.95)
        if not r.get("success"):
            print("创建 EntryPanel 失败:", r.get("error", r))
            return 1
        print("EntryPanel 已创建")
    else:
        print("EntryPanel 已存在")

    # 全屏拉伸 EntryPanel
    client.call("ui_set_rect", name="EntryPanel",
                anchorMinX=0, anchorMinY=0, anchorMaxX=1, anchorMaxY=1,
                pivotX=0.5, pivotY=0.5, posX=0, posY=0, width=0, height=0)

    # 3) 创建 Host / Client 按钮（中文直接传递，JSON \uXXXX 转义保证编码正确）
    btn_defs = [("HostButton", "作为 Host 启动"), ("ClientButton", "作为客户端连接")]
    for btn_name, btn_text in btn_defs:
        r = client.call("gameobject_find", name=btn_name, limit=1)
        objs = r.get("objects") or r.get("list") or []
        if not r.get("success") or not objs:
            r = client.call("ui_create_button", name=btn_name, parent="EntryPanel", text=btn_text, width=220, height=50)
            if not r.get("success"):
                print(f"创建 {btn_name} 失败:", r.get("error", r))
                return 1
            print(f"{btn_name} 已创建")
    client.call("ui_set_rect", name="HostButton",
                anchorMinX=0.5, anchorMinY=0.5, anchorMaxX=0.5, anchorMaxY=0.5,
                pivotX=0.5, pivotY=0.5, posX=0, posY=30, width=220, height=50)
    client.call("ui_set_rect", name="ClientButton",
                anchorMinX=0.5, anchorMinY=0.5, anchorMaxX=0.5, anchorMaxY=0.5,
                pivotX=0.5, pivotY=0.5, posX=0, posY=-30, width=220, height=50)

    # 3.1) 按钮文字样式：黑色、字号、中文字体
    font_path = "Assets/Game/Fonts/NotoSansSC-VariableFont_wght.ttf"
    for btn_name, btn_text in btn_defs:
        child_path = f"{btn_name}/Text"
        for comp_type in ["UnityEngine.UI.Text", "TMPro.TextMeshProUGUI"]:
            r = client.call("component_set_property", path=child_path, componentType=comp_type,
                            propertyName="color", value="0.2,0.2,0.2,1")
            if r.get("success"):
                client.call("component_set_property", path=child_path, componentType=comp_type,
                            propertyName="fontSize", value=20)
                if comp_type == "UnityEngine.UI.Text":
                    client.call("component_set_property", path=child_path, componentType=comp_type,
                                propertyName="font", referencePath=font_path)
                print(f"  {child_path}: 样式已设置 ({comp_type})")
                break
        else:
            print(f"  未找到 {child_path} 的 Text 组件")

    # 4) 在 Canvas 上添加 LobbyEntryUI（若尚未添加）
    r = client.call("gameobject_find", component="LobbyEntryUI", limit=1)
    objs = r.get("objects") or r.get("list") or []
    if not r.get("success") or not objs:
        r = client.call("component_add", name="Canvas", componentType="Game.LobbyEntryUI")
        if not r.get("success"):
            print("添加 LobbyEntryUI 失败:", r.get("error", r))
            return 1
        print("Canvas 上已添加 LobbyEntryUI")

    # 5) 绑定 LobbyEntryUI 的四个引用
    for prop, ref in [
        ("_entryPanel", "EntryPanel"),
        ("_lobbyPanel", "Panel"),
        ("_hostButton", "HostButton"),
        ("_clientButton", "ClientButton"),
    ]:
        r = client.call("component_set_property", name="Canvas", componentType="Game.LobbyEntryUI",
                        propertyName=prop, referenceName=ref)
        if not r.get("success"):
            print(f"设置 LobbyEntryUI.{prop} 失败:", r.get("error", r))
        else:
            print(f"LobbyEntryUI.{prop} -> {ref}")

    # 6) 保存场景
    r = client.call("scene_save")
    if not r.get("success"):
        print("保存场景失败:", r.get("error", r))
        return 1
    print("Lobby 场景已保存，入口 UI 设置完成。")
    return 0

if __name__ == "__main__":
    sys.exit(main())
