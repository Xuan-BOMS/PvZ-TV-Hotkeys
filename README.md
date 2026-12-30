# PvZ TV 快捷键

适用于《植物大战僵尸》PvZ TV 对战版的 Windows 选卡助手。助手会分别识别植物和僵尸的六槽或七槽卡栏。数字键按从左到右的顺序拿起本方卡片，再用鼠标左键放置。

## 下载

| 文件 | 适用场景 |
| --- | --- |
| [免安装版 EXE](https://github.com/Xuan-BOMS/PvZ-TV-Hotkeys/releases/latest/download/PvZTVHotkeys.exe) | 下载后直接双击，一个文件即可运行 |
| [安装版 EXE](https://github.com/Xuan-BOMS/PvZ-TV-Hotkeys/releases/latest/download/PvZTVHotkeys-Setup.exe) | 安装到当前 Windows 用户并创建开始菜单快捷方式 |
| [SHA-256 校验清单](https://github.com/Xuan-BOMS/PvZ-TV-Hotkeys/releases/latest/download/SHA256SUMS.txt) | 核对下载文件是否完整 |
| [发布记录](https://github.com/Xuan-BOMS/PvZ-TV-Hotkeys/releases) | 查看版本和更新内容 |

发布文件暂未签名。Windows 可能提示未知发行者，请只从此仓库下载并核对 SHA-256。安装版无需管理员权限。

## 快速开始

1. 启动游戏，再打开助手。若自动查找未定位到游戏，点击「浏览」选择游戏目录下的 `Lawn.exe`。
2. 选择 **植物**或 **僵尸**。也可在助手窗口按 `F7` 提前切换，阵营会立即高亮并保存。点击「启用快捷键」，右上角会显示「已启用」。
3. 切回对战，等双方卡槽显示。将鼠标放在游戏窗口内，六槽按 `1–6` 选卡，七槽还可按 `7`。选好后左键点击目标位置。

| 按键 | 功能 |
| --- | --- |
| 主键盘 `1–7` | 按位置选择本方卡片，六槽时按 `7` 不选卡 |
| 小键盘 `1–7` | 在设置中启用后，同样可以选卡 |
| `F7` | 在助手窗口切换阵营，启用后也可在对战中切换 |
| `F8` | 在对战中暂停或恢复快捷键 |

最小化后助手在托盘继续运行，关闭窗口会退出。校准、常见问题及文件校验见[中文使用指南](docs/使用指南.md)。

## 兼容性与隐私

- 适用的游戏包为 2026-12-29 发布的 PvZ TV Windows x64 对战测试版，联机协议版本为 3238。助手会检查游戏程序和关键资源。其他游戏版本未验证。
- 发布目标为 64 位 Windows 10/11，使用系统的 .NET Framework 桌面运行环境。当前回归在 Windows x64 上完成，未验证 ARM64、32 位 Windows 或真实联网对战。
- 自动查找优先检查正在运行的游戏和上次使用的路径，再检查助手附近及桌面、下载、当前用户的程序目录。助手不会扫描整块磁盘。
- 首次启用后，仅当匹配的游戏窗口处于前台时，每秒约 8 次在内存中读取游戏窗口顶部，确认卡栏出现并识别卡槽数量。按数字键时会再次确认。为支持 `F8` 恢复，暂停期间仍会检查该区域。退出助手即停止。
- 助手不保存或上传画面，不记录键盘输入，也不联网。选卡只向游戏窗口发送鼠标事件，放置仍由玩家完成。不会改动游戏文件、读取游戏内存或修改联机协议。使用前请确认房间或赛事规则允许辅助选卡。

## 构建

在 64 位 Windows 的 PowerShell 中执行：

```powershell
.\pack.ps1
```

`build.ps1` 使用系统 .NET Framework 的编译器。构建无需下载游戏或第三方依赖，发布文件输出到 `release`。布局回归和合成卡栏检查会随打包运行。如拥有适配的游戏包，可通过 `-GameRoot` 额外测试本地游戏验证与 SDL3 事件。安装、更新和卸载回归使用 `-TestInstall`，需要没有安装本工具的测试用户环境。

## 许可证

源代码公开，采用 [PolyForm Noncommercial License 1.0.0](LICENSE)。按条款允许非商业使用、修改和再分发。分发时须一并提供许可证条款或其链接，以及 [NOTICE.txt](NOTICE.txt) 中的署名。完整条件以许可证为准。

Required Notice: Copyright Xuan-BOMS (https://github.com/Xuan-BOMS)

仓库仅发布独立助手及其工程，不包含游戏程序和游戏素材。
