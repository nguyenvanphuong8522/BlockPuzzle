# Build launcher: a small window with one button per platform (Android APK, Windows, WebGL) and a "Development" box
# that switches every button to its development build.
# - Unity Editor open on this project: asks it to run the matching "Build/..." menu (watch progress in the Editor).
# - Editor closed: runs Unity in batch mode (BuildScript.<Method>), shows when it is done and opens the output folder.
# Start: the "Pal Rush Build" shortcut on the Desktop, or
#   powershell -ExecutionPolicy Bypass -File Tools/BuildMenu.ps1
# (Re)create the shortcut: powershell -ExecutionPolicy Bypass -File Tools/BuildMenu.ps1 -CreateShortcut

param([switch]$CreateShortcut)

$ErrorActionPreference = "Stop"
$project = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$unityExe = "C:\Program Files\Unity\Hub\Editor\6000.3.18f1\Editor\Unity.exe"
$unityCli = Join-Path $env:LOCALAPPDATA "Unity\bin\unity.exe"

if ($CreateShortcut) {
    $shell = New-Object -ComObject WScript.Shell
    $link = $shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Desktop')) "Pal Rush Build.lnk"))
    $link.TargetPath = "powershell.exe"
    $link.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$PSCommandPath`""
    $link.WorkingDirectory = $project
    $link.IconLocation = "$unityExe,0"
    $link.Save()
    Write-Host "Shortcut created on the Desktop."
    return
}

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

# One button per platform; the "Development" box picks which build it runs. Each build: label, BuildScript method,
# "Build/..." menu in the Editor, output folder (relative to the project). Dev = $null: no development build (button
# greyed out while the box is ticked).
$platforms = @(
    @{ Name = "Android"
       Release = @{ Label = "Android APK";           Method = "BuildAndroid";            Menu = "Build/Build Android (CI)";            Out = "Build\Android" }
       Dev     = @{ Label = "Android (Development)"; Method = "BuildAndroidDevelopment"; Menu = "Build/Build Android (Development)"; Out = "Build\AndroidDev" } },
    @{ Name = "Windows"
       Release = @{ Label = "Windows (Release)";     Method = "BuildWindows";            Menu = "Build/Build Windows (Release)";       Out = "Build" }
       Dev     = @{ Label = "Windows (Development)"; Method = "BuildWindowsDevelopment"; Menu = "Build/Build Windows (Development)"; Out = "Build\WindowsDev" } },
    @{ Name = "WebGL"
       Release = @{ Label = "WebGL";                 Method = "BuildWebGL";              Menu = "Build/Build WebGL";                   Out = "Build\WebGL" }
       Dev     = $null }
)

function Test-EditorOpen {
    # The Editor holds Temp\UnityLockfile while the project is open.
    $lock = Join-Path $project "Temp\UnityLockfile"
    if (-not (Test-Path $lock)) { return $false }
    try { $s = [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None'); $s.Close(); return $false } catch { return $true }
}

$form = New-Object Windows.Forms.Form
$form.Text = "Pal Rush Survivors - Build"
$form.Size = New-Object Drawing.Size(380, 376)
$form.StartPosition = "CenterScreen"
$form.FormBorderStyle = "FixedDialog"
$form.MaximizeBox = $false
$form.Font = New-Object Drawing.Font("Segoe UI", 10)

$devBox = New-Object Windows.Forms.CheckBox
$devBox.Text = "Development (bảng debug, log đầy đủ, profiler)"
$devBox.Location = New-Object Drawing.Point(20, 16)
$devBox.Size = New-Object Drawing.Size(330, 26)
$form.Controls.Add($devBox)

$status = New-Object Windows.Forms.Label
$status.Location = New-Object Drawing.Point(20, 228)
$status.Size = New-Object Drawing.Size(330, 50)
$status.Text = "Chọn bản muốn build."
$form.Controls.Add($status)

$logButton = New-Object Windows.Forms.Button
$logButton.Text = "Xem log"
$logButton.Location = New-Object Drawing.Point(20, 280)
$logButton.Size = New-Object Drawing.Size(100, 28)
$logButton.Enabled = $false
$form.Controls.Add($logButton)

$folderButton = New-Object Windows.Forms.Button
$folderButton.Text = "Mở thư mục Build"
$folderButton.Location = New-Object Drawing.Point(130, 280)
$folderButton.Size = New-Object Drawing.Size(150, 28)
$folderButton.Add_Click({ Start-Process explorer.exe (Join-Path $project "Build") })
$form.Controls.Add($folderButton)

$script:proc = $null
$script:current = $null
$script:logFile = $null
$buttons = @()

# The build a platform button runs now (release, or development when the box is ticked; $null = none).
function Get-SelectedBuild($platform) { if ($devBox.Checked) { $platform.Dev } else { $platform.Release } }

# Button texts follow the box; a platform without that build is greyed out. Everything off while a build runs.
function Update-Buttons {
    $busy = $script:proc -ne $null
    $devBox.Enabled = -not $busy
    foreach ($btn in $buttons) {
        $sel = Get-SelectedBuild $btn.Tag
        $btn.Text = if ($sel) { $sel.Label } else { "$($btn.Tag.Name) (không có bản Development)" }
        $btn.Enabled = (-not $busy) -and ($sel -ne $null)
    }
}

$timer = New-Object Windows.Forms.Timer
$timer.Interval = 2000
$timer.Add_Tick({
    if ($script:proc -eq $null) { return }
    $elapsed = [int]((Get-Date) - $script:proc.StartTime).TotalSeconds
    if (-not $script:proc.HasExited) {
        $status.Text = "Đang build $($script:current.Label)... $([int]($elapsed / 60))m $($elapsed % 60)s"
        return
    }
    $timer.Stop()
    $ok = $script:proc.ExitCode -eq 0 -and (Select-String -Path $script:logFile -Pattern "Build result: Succeeded" -Quiet)
    if ($ok) {
        $status.Text = "Xong: $($script:current.Label)."
        $out = Join-Path $project $script:current.Out
        if (Test-Path $out) { Start-Process explorer.exe $out }
    } else {
        $status.Text = "Build lỗi ($($script:current.Label)). Bấm Xem log."
        [Windows.Forms.MessageBox]::Show("Build $($script:current.Label) bị lỗi. Xem log để biết chi tiết.", "Build", "OK", "Error") | Out-Null
    }
    $script:proc = $null
    Update-Buttons
})

$logButton.Add_Click({ if ($script:logFile -and (Test-Path $script:logFile)) { Start-Process notepad.exe $script:logFile } })

$y = 52
foreach ($platform in $platforms) {
    $button = New-Object Windows.Forms.Button
    $button.Tag = $platform
    $button.Location = New-Object Drawing.Point(20, $y)
    $button.Size = New-Object Drawing.Size(330, 48)
    $button.Add_Click({
        $b = Get-SelectedBuild $this.Tag
        if ($b -eq $null) { return }
        if (Test-EditorOpen) {
            # The project is open: the Editor runs the build itself (batch mode cannot open a project that is in use).
            & $unityCli --no-banner command --project-path $project --caller plugin --skill unity-cli --timeout 60 "editor invoke_menu" --path $b.Menu | Out-Null
            if ($LASTEXITCODE -eq 0) {
                $status.Text = "Unity Editor đang build $($b.Label). Xem tiến trình trong Editor."
            } else {
                $status.Text = "Không gửi được lệnh tới Editor. Dùng menu $($b.Menu) trong Editor."
            }
            return
        }
        if (-not (Test-Path $unityExe)) {
            [Windows.Forms.MessageBox]::Show("Không tìm thấy Unity tại $unityExe", "Build", "OK", "Error") | Out-Null
            return
        }
        $script:current = $b
        $script:logFile = Join-Path $project "Logs\build-$($b.Method).log"
        $arguments = "-batchmode -quit -projectPath `"$project`" -executeMethod BuildScript.$($b.Method) -logFile `"$($script:logFile)`""
        $script:proc = Start-Process -FilePath $unityExe -ArgumentList $arguments -PassThru -WindowStyle Hidden
        Update-Buttons
        $logButton.Enabled = $true
        $status.Text = "Đang build $($b.Label)..."
        $timer.Start()
    })
    $form.Controls.Add($button)
    $buttons += $button
    $y += 56
}
$devBox.Add_CheckedChanged({ Update-Buttons })
Update-Buttons

$form.Add_FormClosing({
    if ($script:proc -ne $null -and -not $script:proc.HasExited) {
        $answer = [Windows.Forms.MessageBox]::Show("Đang build. Đóng cửa sổ này thì build vẫn chạy tiếp ở nền. Đóng?", "Build", "YesNo", "Question")
        if ($answer -ne "Yes") { $_.Cancel = $true }
    }
})

[void]$form.ShowDialog()
