# Olympium for Windows (win-x64 / win-x86 / win-arm64)

本目录为 **Olympium for Windows** 独立发布包，采用 VB.NET (.NET 8) 与原生 Win32 接口构建，内嵌最新金色东方龙图标（`olympium.ico`），支持 `win-x64`、`win-x86`（32 位）与 `win-arm64` 全架构发布。

## 目录内容

- `windows/`：完整 VB.NET (.NET 8) 源码、Windows/Linux 交叉打包脚本、龙图标资源及 `LICENSE` / `NOTICE` / `THIRD_PARTY_NOTICES.md`
- `BUILD.txt`：Windows PowerShell 与 Linux 交叉打包命令手册

## 核心能力

1. **免管理员一键注册双击关联**：执行 `OlympiumWindows.exe register` 即可在资源管理器双击直接安装并运行 `.deb`/`.rpm`/`.apk`/`.hap`/`.dmg`/`.pkg`/`.elf` 及 Windows `.exe`/`.msi`。
2. **跨架构全平台兼容**：原生 Win32/WoW64/ARM64 Prism + WSL2/QEMU/WSLg 跨架构运行 x86/x86_64/ARM32/ARM64 Linux 软件与 Darling macOS 应用 + WSA/精简 ADB+scrcpy + 精简 OpenHarmony HDC。
3. **跨生态互联互通 + 内置开源 microG**：原生 Win32 剪切板双向同步、统一共享目录 `%USERPROFILE%\OlympiumShared`、Android AppWidget → Windows Adaptive Card 小组件导出，内置开源 microG 核心（Apache-2.0，不含闭源 Play 商店）及可关闭的 Google Play 手动安装指南。
4. **开源许可**：第一方代码采用 **Apache License 2.0**；第三方组件均保留原许可证（详见 `windows/THIRD_PARTY_NOTICES.md`）。

## 使用方法

本目录已包含源码，请按同级目录的 `BUILD.txt` 执行打包或部署。

## 已知安全风险与残余限制

```text
====================================================================
Olympium for Windows — 已知安全风险与残余限制 (KNOWN_VULNERABILITIES.txt)
====================================================================

一、已在本次审计中直接修复的代码漏洞
--------------------------------------------------------------------
1. [已修复] WSL2 Bash 与 Android ADB 命令注入 (CWE-78):
   - windows/CrossPlatformEngine.vb 与 windows/InteropHub.vb 将双引号拼接
     改为严格 PosixSingleQuote + ProcessStartInfo.ArgumentList，彻底阻断含
     $(...) / 反引号的恶意文件名或剪贴板文本触发命令注入。
2. [已修复] Zip-Slip 路径穿越与 Zip-Bomb (CWE-22 / CWE-409):
   - windows/CrossPlatformEngine.vb 新增 SafeExtractZip（规范路径校验 +
     256 MB 解压上限 + 8192 文件上限），并为 WSL2 侧 .rpm 解包加入
     --no-absolute-filenames 及剥离 SUID/SGID 位。
3. [已修复] 共享文件名注入:
   - ShareFileToEcosystems 对文件名进行白名单清洗并通过 ArgumentList 调用 adb。

二、无法单靠本项目代码根除的已知风险
--------------------------------------------------------------------
1. [高] Windows 原生 .exe/.msi 无额外沙箱 + 未强制 Authenticode 代码签名校验
   - 风险：双击启动的 Windows .exe/.msi 直接以当前用户权限运行；如果未购买
     商业 EV 代码签名证书，SmartScreen 也会提示未知发布者。
   - 缓解建议：仅运行可信软件，保持 Windows Defender 实时防护开启。

2. [中] WSL2 与宿主 Windows 文件系统互通 (/mnt/c)
   - 风险：在 WSL2 内运行的跨架构 Linux 或 Darling 程序默认可通过 /mnt/c 读写
     当前用户的 Windows 文档目录。
   - 缓解建议：对高风险跨平台软件在 /etc/wsl.conf 中关闭 automount 或使用
     Windows Sandbox 隔离运行。

3. [中] 剪贴板跨边界同步与 ADB/WSA 暴露风险
   - 风险：Win32 剪贴板同步到 Android/WSL2 时可能带出敏感凭据；WSA/ADB 调试
     端口 (58526/5555) 如绑定到非回环网卡存在未授权访问风险。
   - 缓解建议：仅绑定 127.0.0.1，复制密码时关闭剪贴板同步。
```
