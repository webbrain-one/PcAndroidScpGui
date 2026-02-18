#!/data/data/com.termux/files/usr/bin/bash
# 停止 sshd
pkill sshd >/dev/null 2>&1 || true

if command -v termux-toast >/dev/null 2>&1; then
  termux-toast "sshd 已停止" || true
else
  echo "sshd 已停止"
fi
