# Olympium for Windows (win-x64 / win-x86 / win-arm64)

**Olympium for Windows** 采用 VB.NET (.NET 8) 与原生 Win32 接口构建，内嵌最新金色东方龙图标（`assets/olympium.ico`），支持 `win-x64`、`win-x86`（32 位）与 `win-arm64` 全架构发布。

项目主页：https://olympium.net

## 目录内容

- `OlympiumWindows.vbproj` 与 `.vb` 源码：完整 VB.NET (.NET 8) 工程
- `package-windows.ps1` / `package-windows.sh`：Windows PowerShell 与 Linux 交叉打包脚本
- `assets/`：龙图标资源（`olympium.ico`、`olympium-1024.png`、`olympium-transparent-1024.png`）
- `LICENSE` / `NOTICE` / `THIRD_PARTY_NOTICES.md`
- `BUILD.txt`：Windows PowerShell 与 Linux 交叉打包命令手册
- `KNOWN_VULNERABILITIES.txt`：已修复漏洞清单与无法单靠代码根除的残余安全风险说明

## 核心能力

1. **免管理员一键注册双击关联**：执行 `OlympiumWindows.exe register` 即可在资源管理器双击直接安装并运行 `.deb`/`.rpm`/`.apk`/`.hap`/`.dmg`/`.pkg`/`.elf` 及 Windows `.exe`/`.msi`。
2. **跨架构全平台兼容**：原生 Win32/WoW64/ARM64 Prism + WSL2/QEMU/WSLg 跨架构运行 x86/x86_64/ARM32/ARM64 Linux 软件与 Darling macOS 应用 + WSA/精简 ADB+scrcpy + 精简 OpenHarmony HDC。
3. **跨生态互联互通 + 内置开源 microG**：原生 Win32 剪切板双向同步、统一共享目录 `%USERPROFILE%\OlympiumShared`、Android AppWidget → Windows Adaptive Card 小组件导出，内置开源 microG 核心（Apache-2.0，不含闭源 Play 商店）及可关闭的 Google Play 手动安装指南。
4. **开源许可**：第一方代码采用 **Apache License 2.0**；第三方组件均保留原许可证（详见 `THIRD_PARTY_NOTICES.md`）。

## 使用方法

在仓库根目录按 `BUILD.txt` 执行打包或部署。
