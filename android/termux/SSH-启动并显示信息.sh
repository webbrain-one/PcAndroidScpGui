#!/data/data/com.termux/files/usr/bin/bash
set -u

LOG_FILE="$HOME/ssh_widget.log"
LAST_FILE="$HOME/ssh_widget.last"
HOLD_SECONDS="${WIDGET_HOLD_SECONDS:-60}"

log() {
  printf '[%s] %s\n' "$(date '+%Y-%m-%d %H:%M:%S')" "$1" >> "$LOG_FILE"
}

on_err() {
  log "ERROR: line=$1 cmd=$2"
}

trap 'on_err $LINENO "$BASH_COMMAND"' ERR
log "----- SSH-start invoked -----"

# 说明：
# - 使用 Termux + OpenSSH 提供 SSH/SFTP 服务
# - 默认对外端口 8022（Termux 常用端口）
# - 默认文件目录：手机存储 Download/ -> ~/storage/shared/Download/

# 第一次需要授予存储权限，否则无法访问 ~/storage/shared/Download/
if [ ! -d "$HOME/storage/shared" ]; then
  termux-setup-storage >/dev/null 2>&1 || true
fi

has_cmd() { command -v "$1" >/dev/null 2>&1; }

toast() {
  if has_cmd termux-toast; then
    termux-toast "$1" || true
  else
    echo "$1"
  fi
  log "$1"
}

dialog() {
  if has_cmd termux-dialog; then
    termux-dialog -t "$1" -i "$2" >/dev/null || true
  else
    echo "$1"
    printf '%b\n' "$2"
  fi
  log "$1"
  log "$2"
}

ensure_deps() {
  if ! has_cmd sshd; then
    toast "缺少 openssh：请在 Termux 执行 pkg install openssh"
    return 1
  fi
  if ! has_cmd ssh-keygen; then
    toast "缺少 openssh 组件：请在 Termux 执行 pkg install openssh"
    return 1
  fi
  return 0
}

ensure_deps || exit 1

# 如果你还没设置过密码，请先在 Termux 里手动执行：passwd
# 这里不强制执行 passwd，避免 Widget 场景交互失败
if [ ! -f "$HOME/.ssh/.passwd_inited" ]; then
  mkdir -p "$HOME/.ssh"
  toast "首次使用：请在 Termux 里运行 passwd 设置一次密码（仅首次配对需要）"
  if ! has_cmd termux-dialog || ! has_cmd termux-toast; then
    echo "提示：可选安装 termux-api 以获得弹窗/Toast：pkg install termux-api"
  fi
  touch "$HOME/.ssh/.passwd_inited"
fi

# 启动 sshd
pkill sshd >/dev/null 2>&1 || true
if ! sshd >/dev/null 2>&1; then
  toast "sshd 启动失败：请在 Termux 手动运行 sshd 查看错误（日志：$LOG_FILE）"
  exit 1
fi

if ! pgrep sshd >/dev/null 2>&1; then
  toast "sshd 未在运行：请在 Termux 手动运行 sshd 查看错误（日志：$LOG_FILE）"
  exit 1
fi

get_ipv4() {
  # 说明：你这台设备上连 ip addr/route 都会报 "Cannot bind netlink socket: Permission denied"
  # 因此这里完全不依赖 ip 命令，改为优先 getprop，其次 ifconfig(若存在)。

  local ip

  # 1) getprop（不同 ROM 字段可能不同）
  ip=$(getprop dhcp.wlan0.ipaddress 2>/dev/null | tr -d '\r')
  if [ -n "${ip}" ]; then echo "${ip}"; return 0; fi

  ip=$(getprop dhcp.wifi.ipaddress 2>/dev/null | tr -d '\r')
  if [ -n "${ip}" ]; then echo "${ip}"; return 0; fi

  ip=$(getprop dhcp.eth0.ipaddress 2>/dev/null | tr -d '\r')
  if [ -n "${ip}" ]; then echo "${ip}"; return 0; fi

  # 2) ifconfig（有些系统有 toybox/busybox ifconfig）
  if has_cmd ifconfig; then
    # wlan0 优先
    ip=$(ifconfig wlan0 2>/dev/null | awk '/inet /{print $2}' | head -n 1)
    if [ -n "${ip}" ]; then echo "${ip}"; return 0; fi
    # 兜底：取第一个 inet
    ip=$(ifconfig 2>/dev/null | awk '/inet /{print $2}' | grep -v '^127\.' | head -n 1)
    if [ -n "${ip}" ]; then echo "${ip}"; return 0; fi
  fi

  return 1
}

# 获取本机局域网 IPv4
IP="$(get_ipv4 || true)"
PORT=8022

# 用户名（Windows 端需要填写）
USER_NAME="$(whoami 2>/dev/null || true)"

# 主机指纹（用于电脑端首次确认）
FP=$(ssh-keygen -lf /data/data/com.termux/files/usr/etc/ssh/ssh_host_rsa_key.pub 2>/dev/null | awk '{print $2}')

INFO_TEXT="用户名: ${USER_NAME}\nIP: ${IP}\n端口: ${PORT}\n指纹: ${FP}\n\n默认目录:\n~/storage/shared/Download/"

# 写入“最后一次启动信息”，方便 Widget 闪退/自动关闭时查看
printf '%b\n' "${INFO_TEXT}" > "$LAST_FILE" 2>/dev/null || true

dialog "SCP/SSH 服务已启动" "${INFO_TEXT}"

if [ -z "${IP}" ]; then
  toast "未能自动获取IP：请到手机 Wi-Fi 详情页查看 IP 地址"
fi

# Termux:Widget 执行结束会自动关闭界面，为了让用户能看到信息，这里默认短暂停留。
if [ "${HOLD_SECONDS}" -gt 0 ] 2>/dev/null; then
  echo "（${HOLD_SECONDS}s 后自动退出；可在 Termux 执行：cat $LAST_FILE 查看信息）"
  sleep "${HOLD_SECONDS}" || true
fi
