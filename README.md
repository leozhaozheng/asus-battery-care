# ASUS Battery Care (No MyASUS Required)

A tiny (~20 KB), zero-dependency, single-file Windows utility to quickly toggle **ASUS Battery Care Mode (80% charge limit)** without installing MyASUS, Armoury Crate, or running any background service.

一个极简（约 20 KB）、零依赖、单文件源码的 Windows 小工具，无需安装 MyASUS 或任何常驻后台服务，一键切换 **华硕电池保养模式（80% 充电上限）**。

## Screenshots / 界面预览

| English | 中文 |
| :---: | :---: |
| ![English UI](assets/screenshot-en.png) | ![中文界面](assets/screenshot-zh.png) |

---

## Features / 功能特点

- **Zero bloat / 零依赖无常驻**：Compiles directly with Windows' built-in `.NET Framework csc.exe` — no SDK, no installer, no background daemon.
- **No Admin / UAC required / 无需管理员权限**：Communicates directly with ASUS's factory-installed `\\.\ATKACPI` kernel driver (`IOCTL 0x0022240C`, `DEVS 0x00120057`).
- **Three Modes / 三种模式一键切换**：
  1. **Battery Care Mode (80%) / 开启保养模式 (80%)** — Caps charge at 80% on AC power and restores it automatically on logon.
  2. **One-Time Full Charge (100%) / 临时充满一次 (100%)** — Charges to 100% for travel, then automatically restores 80% on next boot.
  3. **Full Capacity Mode (100%) / 关闭保养模式 (100%)** — Disables the charge cap persistently.
- **Bilingual UI (中文 / EN) / 界面中英切换**：Auto-detects system language with a one-click `EN` / `中文` toggle button.
- **High-DPI Ready / 高分屏适配**：Crisp layout on 150%–200% OLED laptop displays.
- **Silent CLI Support / 支持静默命令行调用**：Ideal for Task Scheduler or hotkeys.

---

## Requirements / 运行条件

- An ASUS laptop running Windows 10/11 (tested on **ASUS Vivobook S 14 S5406SA**).
- The standard **ASUS System Control Interface** driver (`ATKWMIACPIIO` / `\\.\ATKACPI`), which Windows Update installs automatically on ASUS laptops (MyASUS app itself is **not** needed).

---

## Quick Start / 快速使用

### 1. Download or Build / 直接下载或自行编译

- **Download / 直接下载**：Grab the latest `AsusBatteryCare.exe` (built automatically by GitHub Actions) from [Releases](https://github.com/leozhaozheng/asus-battery-care/releases).
- **Or build from source / 或从源码编译**（uses Windows' built-in `csc.exe`, zero dev tools needed）：
  ```powershell
  .\build.ps1
  ```

### 2. Optional: Auto-apply on logon & Start Menu shortcut / 可选：配置开机自动恢复与开始菜单快捷方式

```powershell
.\install.ps1
```

Because ASUS Embedded Controllers may reset the 80% cap back to 100% after a full shutdown, `install.ps1` registers a lightweight Windows Task Scheduler logon task (`ASUS-Battery-Care-Auto`) that silently runs `AsusBatteryCare.exe --apply` 15 seconds after logon.

To remove the scheduled task, Start Menu shortcut, and restore 100% charging:

```powershell
.\uninstall.ps1
```

---

## CLI Usage / 命令行参数

Run without arguments to open the GUI, or pass an argument for silent execution (no window):

| Command | Action |
| :--- | :--- |
| `AsusBatteryCare.exe 80` (or `on`, `care`) | Enable 80% Battery Care Mode & save |
| `AsusBatteryCare.exe temp100` (or `once`) | Allow 100% now; restore 80% on next boot |
| `AsusBatteryCare.exe 100` (or `off`, `full`) | Disable limit (100%) & save |
| `AsusBatteryCare.exe toggle` | Toggle between 80% and 100% |
| `AsusBatteryCare.exe --apply` | Silently re-apply saved `BootLimit` (with retry) |

---

## How It Works / 实现原理

ASUS exposes battery charge limit control through the ACPI `DEVS` method (`0x53564544`) with Device ID `0x00120057` (`ASUS_WMI_DEVID_RSOC`) via the `\\.\ATKACPI` driver (`IOCTL 0x0022240C`). Because this hardware register is write-only on most ASUS models, `AsusBatteryCare` persists the selected mode and UI language in a local `state.ini` next to the executable.

---

## License

[MIT](LICENSE)
