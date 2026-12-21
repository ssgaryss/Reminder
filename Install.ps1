$ErrorActionPreference = 'Stop'

# A per-user install keeps the scheduled task independent of the source directory.
$source = Join-Path $PSScriptRoot 'bin\Release\net48\RestReminder.exe'
$directory = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'RestReminder'
$exe = Join-Path $directory 'RestReminder.exe'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) '晚安提醒.lnk'

if (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
    throw '请先在项目目录运行 dotnet build RestReminder.csproj -c Release --source .'
}
if (Test-Path -LiteralPath $exe) {
    if ((Get-Item -LiteralPath $exe).VersionInfo.ProductName -ne '晚安提醒') {
        throw "已有同名程序，已停止安装。$exe"
    }
}
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($shortcut)
if ((Test-Path -LiteralPath $shortcut) -and $link.TargetPath -ne $exe) {
    throw "已有同名快捷方式，已停止安装。$shortcut"
}

New-Item -ItemType Directory -Path $directory -Force | Out-Null
Copy-Item -LiteralPath $source, "$source.config" -Destination $directory -Force
$process = Start-Process -FilePath $exe -ArgumentList '--enable' -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode -ne 0) {
    throw "未能开启提醒。请打开 $exe 检查计划任务。"
}
$link.TargetPath = $exe
$link.WorkingDirectory = $directory
$link.Description = '管理每晚 23:00 的休息提醒和自动休眠'
$link.IconLocation = "$exe,0"
$link.Save()
Write-Output "已开启晚安提醒。$exe"
