# 一键启动 Windows 端 GUI（首次会自动还原/构建）
# 运行方式：右键“使用 PowerShell 运行” 或在 PowerShell 里执行： .\启动PcAndroidScpGui.ps1

$ErrorActionPreference = "Stop"

$project = Join-Path $PSScriptRoot "..\..\src\PcAndroidScpGui\PcAndroidScpGui.csproj"

Write-Host "启动 PcAndroidScpGui..."
# 为了“开箱即用”，这里直接 dotnet run；如果你想更快启动，可以先 build 再运行生成的 exe

dotnet run --project $project
