# 把本目录下的两个 .sh 脚本复制到手机 Termux 的 Widget 目录（需要你手动操作）
# 说明：PowerShell 无法直接写入手机的 Termux 私有目录。
# 你需要：
# 1) 把 SSH-启动并显示信息.sh 和 SSH-停止.sh 复制到手机（任意位置，比如 Download）
# 2) 在手机 Termux 里执行：
#    mkdir -p ~/.shortcuts
#    cp ~/storage/shared/Download/SSH-启动并显示信息.sh ~/.shortcuts/
#    cp ~/storage/shared/Download/SSH-停止.sh ~/.shortcuts/
#    chmod +x ~/.shortcuts/SSH-启动并显示信息.sh ~/.shortcuts/SSH-停止.sh
# 3) 桌面添加 Termux:Widget，即可一键启动/停止
