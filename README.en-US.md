# PcAndroidScpGui (PC <-> Android)

[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

A **high-speed bidirectional file transfer** tool between Windows PC and Android (Termux), based on **SSH/SFTP**.

In real-world testing under a WiFi 6 environment, transfer speeds reached at least 80% of the theoretical maximum.
Developer test: Transferring a 5GB file took 1m 7s.

Detail video: https://www.bilibili.com/video/BV1pZZtB8ED5/

**Android side:** Termux runs `sshd` as the server.

**Windows side:** A WPF GUI program (SSH.NET) acting as the client, providing **one-time pairing (passwordless)** + **upload/download**.

<img width="1722" height="1006" alt="screen" src="https://github.com/user-attachments/assets/21fdbc1d-a68f-4639-97af-ee20e663618f" />

## Key Features

- Passwordless access after initial pairing (automatically writes to the phone's `~/.ssh/authorized_keys`).
- Upload/download progress bars + real-time average speed + ETA (Estimated Time of Arrival).
- Automatically remembers last connection info (IP/Port/Username/Default directory) for auto-filling on next launch.
- Android desktop widget for one-click start/stop of `sshd` (via Termux:Widget).

## Download (Release)

Please download from GitHub Releases:

- Windows program: `PcAndroidScpGui-*.zip`
- Android scripts and Windows tools: `android-termux-scripts.zip`

Requirements: Windows requires **.NET 8 Desktop Runtime (x64)**.

## Quick Start

1. Install Termux and Termux:Widget on your phone.
2. Run the following in Termux to install dependencies: `pkg install openssh`
3. Set a password once (used for initial pairing): `pkg install termux-auth` then `passwd`
4. Grant storage permission: `termux-setup-storage`
5. Run `PcAndroidScpGui.exe` on your PC, enter the IP/Port/Username, and click "Initial Pairing" to set up passwordless access.

Below is the complete configuration and installation process.

## Directory Structure

```bash
tools/windows/
  adb_安装TermuxWidget脚本.bat: One-click script to push Android scripts to the phone's Download folder (automatically falls back under Android 16)
  启动PcAndroidScpGui.ps1: One-click launch for development (dotnet run)

android/termux/
  SSH-启动并显示信息.sh: Starts sshd on the phone and outputs IP/fingerprint
  SSH-停止.sh: Stops sshd on the phone

src/PcAndroidScpGui/: Windows WPF source code
```

## Dependencies

### Android (Phone side)

- Termux
- Termux:Widget (usually included)
- OpenSSH installed in Termux: `pkg install openssh`

`termux-api` is not mandatory. If not installed, scripts will automatically fall back to `echo` output without errors.

### Windows (PC side)

- Windows 10/11
- .NET SDK (8.0+ recommended)
- ADB (Optional): If ADB is not installed, `adb_安装TermuxWidget脚本.bat` will automatically download and configure it (downloaded from official Google sources, may require a VPN/proxy in some regions).

## Step-by-Step Setup (Skip to Step 8 if already configured)

### Step 0: Install App
Install Termux on your phone.

### Step 1: Install OpenSSH in Termux
```bash
pkg update
pkg install openssh
```

### Step 2: Set Login Password (Required for initial pairing)
Note: The command is `passwd`, not `password`.
If `passwd` is not found, install `termux-auth` first.
```bash
pkg install termux-auth
passwd
```

### Step 3: Grant Termux Access to Phone Storage
```bash
termux-setup-storage
```
If prompted to rebuild `~/storage`, enter `y` (this will not delete actual storage content).

### Step 4: Push Android Scripts via ADB (PC Operation)
Run on PC: `tools/windows/adb_安装TermuxWidget脚本.bat`

The script will push files to the phone's Download folder:
```bash
/sdcard/Download/SSH-start.sh
/sdcard/Download/SSH-stop.sh
```

### Step 5: Install Scripts to Termux:Widget Directory (Phone Operation)
Open Termux and enter:
```bash
mkdir -p ~/.shortcuts
cp /sdcard/Download/SSH-start.sh ~/.shortcuts/
cp /sdcard/Download/SSH-stop.sh ~/.shortcuts/
chmod +x ~/.shortcuts/SSH-start.sh ~/.shortcuts/SSH-stop.sh
```

### Step 6: Add Widget to Home Screen
Long-press blank area on home screen -> Widgets (may be labeled as Android Widgets or similar depending on OS) -> Termux:Widget.

After adding, you will see two buttons: `SSH-start.sh` and `SSH-stop.sh`.

### Step 7: Start sshd on Phone
Click `SSH-start.sh`.

Note: The Termux:Widget interface closes automatically after 60s.
You can check the last startup information in Termux using:
```bash
cat ~/ssh_widget.last
tail -n 80 ~/ssh_widget.log
```

### Step 8: Launch PC GUI and Initial Pairing
Run the released `PcAndroidScpGui.exe`.

Fill in the interface:
- **Phone IP**: Use the local network IP on the same Wi-Fi (usually `192.168.x.x` / `10.x.x.x` / `172.16-31.x.x`).
  - Note: If the IP read by Termux differs from the actual IP, use the actual IP.
  - Path: Phone Settings -> WLAN -> Network Details (or Wi-Fi icon) -> IP Address.
- **Port**: 8022
- **Username**: The username will be displayed by `SSH-start.sh` (or run `whoami` in Termux).
- **Default Directory**: `/data/data/com.termux/files/home/storage/shared/Download/`

Then click "Initial Pairing", enter the password set via `passwd`, and confirm the host fingerprint as prompted.
Subsequent connections will not require a key; just click "Test Connection".

### Step 9: Transfer Files
- **Upload**: PC $\rightarrow$ Phone Download folder.
- **Download**: Phone Download folder $\rightarrow$ PC `C:\Users\<User>\Downloads`.

## PC Utility Features

- **Auto-fill connection info**: IP/Port/Username/Default directory are saved to `%AppData%\PcAndroidScpGui\settings.json` and auto-filled on next launch.
- **Transfer Speed & ETA**: Real-time average speed and estimated remaining time are displayed next to the progress bar.

## FAQ

### Q1: Why does ADB fail to write to `/data/data/com.termux/...` on Android 16?
This is due to app sandboxing restrictions (not allowed for non-root users). Therefore, the script falls back to `/sdcard/Download/`, and Termux copies it into `~/.shortcuts` internally.

### Q2: `termux-setup-storage` prompts to rebuild `~/storage`
Simply enter `y`. It only rebuilds the symbolic link structure and will not delete your actual files.

### Q3: Windows client says "Not paired/Private key does not exist"
Click "Initial Pairing" first. Once successful, a private key will be generated and written to the phone's `authorized_keys`.

### Q4: Cannot connect to phone
- Ensure you clicked `SSH-start.sh` and `sshd` is running.
- Ensure the phone and PC are on the same Wi-Fi.
- Ensure the port is 8022.
- If there is a firewall or AP isolation enabled, allow local network connections.

## License

MIT
