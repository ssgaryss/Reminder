$ErrorActionPreference = 'Stop'

$source = Join-Path $PSScriptRoot 'bin\Release\net48\RestReminder.exe'
$directory = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'RestReminder'
$exe = Join-Path $directory 'RestReminder.exe'
$programs = [Environment]::GetFolderPath('Programs')
$shortcut = Join-Path $programs '桌面提醒.lnk'
$oldShortcut = Join-Path $programs '晚安提醒.lnk'

if (-not (Test-Path -LiteralPath $source -PathType Leaf) -or
    -not (Test-Path -LiteralPath "$source.config" -PathType Leaf) -or
    (Get-Item -LiteralPath $source).VersionInfo.ProductName -ne '桌面提醒') {
    throw '请先在项目目录运行 dotnet build RestReminder.csproj -c Release --source .'
}
if (Test-Path -LiteralPath $exe) {
    if ((Get-Item -LiteralPath $exe).VersionInfo.ProductName -notin @('晚安提醒', '桌面提醒')) {
        throw "已有同名程序，已停止安装。$exe"
    }
    if (Get-Process -Name 'RestReminder' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }) {
        throw '请先退出正在运行的提醒程序，再重新安装。'
    }
}

$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($shortcut)
if ((Test-Path -LiteralPath $shortcut) -and ($link.TargetPath -ne $exe -or $link.Arguments)) {
    throw "已有同名快捷方式，已停止安装。$shortcut"
}

New-Item -ItemType Directory -Path $directory -Force | Out-Null
Copy-Item -LiteralPath $source, "$source.config" -Destination $directory -Force
$process = Start-Process -FilePath $exe -ArgumentList '--enable' -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode -ne 0) {
    throw "未能开启登录启动。请打开 $exe 检查计划任务。"
}

$link.TargetPath = $exe
$link.WorkingDirectory = $directory
$link.Description = '打开桌面提醒，管理提醒和桌面宠物'
$link.IconLocation = "$exe,0"
$link.Save()

if (Test-Path -LiteralPath $oldShortcut -PathType Leaf) {
    $oldLink = $shell.CreateShortcut($oldShortcut)
    if ($oldLink.TargetPath -eq $exe -and -not $oldLink.Arguments) {
        Remove-Item -LiteralPath $oldShortcut
    }
}

Start-ScheduledTask -TaskName 'RestReminder.Desktop' -TaskPath '\'
Write-Output "已开启登录启动并启动桌面宠物。$exe"
