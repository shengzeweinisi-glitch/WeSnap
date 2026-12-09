<p align="center">
  <img src="assets/logo.png" width="112" height="112" alt="WeSnap Logo" />
</p>

<h1 align="center">WeSnap</h1>

<p align="center">
  <strong>轻量、极速、单文件免安装的 Windows 截图 · 标注 · 贴图 · 翻译 · 录屏工具</strong>
</p>

<p align="center">
  <a href="https://github.com/shengzeweinisi-glitch/WeSnap/releases/latest">
    <img src="https://img.shields.io/github/v/release/shengzeweinisi-glitch/WeSnap?style=flat-square&color=07C160" alt="Latest Release" />
  </a>
  <img src="https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D6?style=flat-square" alt="Platform Windows" />
  <img src="https://img.shields.io/badge/Size-~260%20KB%20Single%20EXE-10B981?style=flat-square" alt="Single EXE" />
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-MIT-blue?style=flat-square" alt="MIT License" />
  </a>
</p>

---

## 简介

**WeSnap** 是一款仿微信 / Snipaste 交互体验的纯原生 Windows 桌面效率工具。基于 .NET Framework + Windows 原生 API 构建，**零第三方依赖**，编译后仅一个约 **260 KB** 的绿色单文件 `WeSnap.exe`，双击即可常驻系统托盘运行。

## 核心功能

- **极速截图 (`Alt + A`)**：支持多显示器与高分屏（Per-Monitor DPI Aware）、窗口自动探测吸附、放大镜取色（支持 HEX / RGB 切换并一键复制色值）。
- **丰富标注工具**：矩形、椭圆、箭头、自由画笔、马赛克、文字输入、粗细/字号预设、多色板、撤销/重做。
- **桌面贴图置顶 (`Ctrl + P`)**：将截图贴在屏幕最前端，支持滚轮缩放、透明调节（`Ctrl + 滚轮`）、拖拽与一键复制保存。
- **截图原位翻译 (`Alt + D` / `Ctrl + T`)**：内置 Windows 原生 OCR 文本识别与原位译文覆盖显示，支持免费翻译引擎及自定义 OpenAI 兼容 API。
- **区域 & 窗口/页面录屏 (`R` / `Ctrl + R`)**：
  - 按 `Alt + A` 后可直接点击顶部 `● 录屏 (R)` 胶囊快速进入录屏模式，或在框选/选中窗口后点击工具栏的录屏按钮开始录制。
  - **零外部依赖原生 H.264 MP4 编码**（基于 Windows Media Foundation，无需安装 `ffmpeg`，优先硬件加速并自动回退软件编码）。
  - **窗口自动跟随**：单击选中某个窗口/页面录制时，支持拖动窗口自动跟随录制区域。
  - **不入镜指示与控制**：录制区外侧镂空红框（鼠标 100% 穿透）与可拖拽悬浮控制条（实时计时、暂停/继续、光标录制开关）均通过系统 API 从画面中排除，绝不污染视频。
  - **录完即发**：默认保存至 `我的视频\WeSnap\`，并自动将 MP4 文件复制到剪贴板，可直接到微信 / 飞书 / 聊天框 `Ctrl + V` 发送。

## 立即下载

前往 **[Releases 页面](https://github.com/shengzeweinisi-glitch/WeSnap/releases/latest)** 下载最新版 `WeSnap.exe`（单文件绿色版，无需安装，双击即可运行）。

> **系统要求**：Windows 10 / Windows 11（系统已自带 .NET Framework 4.x 与 Media Foundation，开箱即用）。

## 常用快捷键

| 场景 | 快捷键 | 说明 |
| --- | --- | --- |
| 全局 | `Alt + A` | 开始截图（可在托盘设置中自定义） |
| 全局 | `Alt + D` | 快捷截图原位翻译（可自定义） |
| 截图待选区 | `R` | 切换 截图模式 / 录屏模式 |
| 截图待选区 | `C` / `Shift` | 复制光标像素色值 / 切换 HEX 与 RGB |
| 截图待选区 | `方向键` | 1 像素级微调鼠标位置 |
| 截图已选区 | `1` ~ `6` | 切换 矩形 / 椭圆 / 箭头 / 画笔 / 马赛克 / 文字 |
| 截图已选区 | `Ctrl + R` | 开始录制当前选区或窗口 |
| 截图已选区 | `Ctrl + P` | 贴图置顶到桌面 |
| 截图已选区 | `Ctrl + T` | 翻译当前选区文字 |
| 截图已选区 | `Ctrl + S` | 保存图片到本地 |
| 截图已选区 | `Enter` / 双击 | 复制截图到剪贴板并完成 |
| 截图已选区 | `Ctrl + Z` / `Ctrl + Y` | 撤销 / 重做 |
| 通用 | `Esc` / 右键 | 取消当前操作或退出选区 |

## 从源码构建

无需安装 Visual Studio 或任何第三方 NuGet 包，Windows 10/11 自带的 `.NET Framework 4.x` 编译器即可一键编译：

```powershell
git clone https://github.com/shengzeweinisi-glitch/WeSnap.git
cd WeSnap
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

编译产物位于 `build\WeSnap.exe`。

## 开源协议

本项目基于 [MIT License](LICENSE) 开源，欢迎 Star、Fork 与提交 Issue / PR！
