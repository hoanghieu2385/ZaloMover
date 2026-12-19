# ZaloMover.ps1 — PowerShell 5.1 / Windows 10-11
# Chuyen du lieu Zalo sang o khac (copy -> kiem tra -> doi ten -Old -> junction),
# sau khi Zalo chay duoc tu vi tri moi thi cho xoa thu muc -Old.
# Chay thu logic: powershell -File ZaloMover.ps1 -SelfTest

param([switch]$SelfTest)

$ErrorActionPreference = 'Stop'

$Items = @(
    @{ Name = 'ZaloData';            Path = (Join-Path $env:APPDATA 'ZaloData') }
    @{ Name = 'Zalo';                Path = (Join-Path $env:LOCALAPPDATA 'Programs\Zalo') }
    @{ Name = 'zalo-updater';        Path = (Join-Path $env:LOCALAPPDATA 'zalo-updater') }
    @{ Name = 'ZaloPC';              Path = (Join-Path $env:LOCALAPPDATA 'ZaloPC') }
    @{ Name = 'Zalo Received Files'; Path = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Zalo Received Files') }
)

function Test-Link([string]$p) {
    $i = Get-Item -LiteralPath $p -Force -ErrorAction SilentlyContinue
    return [bool]($i -and $i.LinkType)
}

function Get-LinkTarget([string]$p) {
    $i = Get-Item -LiteralPath $p -Force -ErrorAction SilentlyContinue
    if ($i -and $i.LinkType) { return ($i.Target | Select-Object -First 1) }
    return $null
}

function Get-DirBytes([string]$p) {
    if (-not (Test-Path -LiteralPath $p)) { return [int64]0 }
    return [int64]((Get-ChildItem -LiteralPath $p -Recurse -Force -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum)
}

function Get-FileCount([string]$p) {
    if (-not (Test-Path -LiteralPath $p)) { return 0 }
    return @(Get-ChildItem -LiteralPath $p -Recurse -Force -File -ErrorAction SilentlyContinue).Count
}

function Get-OldPath($item) { "$($item.Path)-Old" }

function Remove-Tree([string]$p) {
    if (Test-Path -LiteralPath $p) {
        Start-Process -FilePath cmd.exe -ArgumentList "/c rd /s /q `"$p`"" -Wait -WindowStyle Hidden
    }
    return -not (Test-Path -LiteralPath $p)
}

function Invoke-MoveItem($item, [string]$root, [scriptblock]$log) {
    $src = $item.Path
    $dst = Join-Path $root $item.Name
    $old = Get-OldPath $item
    if (Test-Link $src) { & $log "  $($item.Name): da la lien ket, bo qua."; return $true }
    if (-not (Test-Path -LiteralPath $src)) { & $log "  $($item.Name): khong co, bo qua."; return $true }
    if (Test-Path -LiteralPath $dst) { & $log "  LOI $($item.Name): $dst da ton tai."; return $false }
    if (Test-Path -LiteralPath $old) { & $log "  LOI $($item.Name): ban cu $old con ton tai."; return $false }

    & $log "  $($item.Name): dang sao chep..."
    & robocopy $src $dst /E /COPY:DAT /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { & $log "  LOI $($item.Name): robocopy ma $LASTEXITCODE."; return $false }

    $n1 = Get-FileCount $src
    $n2 = Get-FileCount $dst
    if ($n2 -lt $n1) { & $log "  LOI $($item.Name): $n1 file nguon / $n2 file dich."; return $false }

    Rename-Item -LiteralPath $src -NewName (Split-Path $old -Leaf)
    & cmd /c mklink /J $src $dst | Out-Null
    if (-not (Test-Link $src)) {
        & $log "  LOI $($item.Name): khong tao duoc lien ket, tra lai ten cu."
        Rename-Item -LiteralPath $old -NewName $item.Name
        return $false
    }
    & $log "  $($item.Name): xong ($n2 file)."
    return $true
}

function Invoke-DeleteOld($item, [scriptblock]$log) {
    $old = Get-OldPath $item
    if (-not (Test-Path -LiteralPath $old)) { return $true }
    if (-not (Remove-Tree $old)) { & $log "  LOI: khong xoa duoc $old"; return $false }
    & $log "  $($item.Name): da xoa ban cu."
    return $true
}

function Invoke-RestoreItem($item, [scriptblock]$log) {
    $src = $item.Path
    $old = Get-OldPath $item
    if (-not (Test-Link $src)) { & $log "  $($item.Name): khong phai lien ket, bo qua."; return $true }

    $target = Get-LinkTarget $src
    & cmd /c rmdir $src | Out-Null

    if (Test-Path -LiteralPath $old) {
        Rename-Item -LiteralPath $old -NewName $item.Name
        & $log "  $($item.Name): da tra ve ban goc."
    }
    elseif ($target -and (Test-Path -LiteralPath $target)) {
        & $log "  $($item.Name): chep nguoc tu $target..."
        & robocopy $target $src /E /COPY:DAT /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { & $log "  LOI $($item.Name): robocopy ma $LASTEXITCODE."; return $false }
        if ((Get-FileCount $src) -lt (Get-FileCount $target)) { & $log "  LOI $($item.Name): chep nguoc thieu file."; return $false }
        & $log "  $($item.Name): da khoi phuc."
    }
    else {
        & $log "  LOI $($item.Name): mat ca dich lan ban cu!"
        return $false
    }

    if ($target) {
        $tRoot = Split-Path $target -Parent
        if (Test-Path -LiteralPath $tRoot) {
            # chi xoa thu muc cua item nay trong root, khong xoa ca root
            Remove-Tree $target | Out-Null
        }
    }
    return $true
}

# ---------------------------------------------------------------- self test
if ($SelfTest) {
    $base = Join-Path $env:TEMP 'ZaloMoverSelfTest'
    Remove-Tree $base | Out-Null
    $src = Join-Path $base 'src\ZaloData'
    $root = Join-Path $base 'target'
    New-Item -ItemType Directory -Path (Join-Path $src 'sub') -Force | Out-Null
    New-Item -ItemType Directory -Path $root -Force | Out-Null
    Set-Content (Join-Path $src 'a.txt') 'hello'
    Set-Content (Join-Path $src 'sub\b.bin') 'world'
    $item = @{ Name = 'ZaloData'; Path = $src }
    $log = { param($m) Write-Host $m }

    $checks = New-Object System.Collections.ArrayList
    function Check([string]$name, $ok) { [void]$checks.Add([pscustomobject]@{ name = $name; ok = [bool]$ok }) }

    Check 'move ok' (Invoke-MoveItem $item $root $log)
    Check 'link created' (Test-Link $src)
    Check 'old kept' ((Get-FileCount (Get-OldPath $item)) -eq 2)
    Check 'target copied' ((Get-FileCount (Join-Path $root 'ZaloData')) -eq 2)
    Check 'delete old' (Invoke-DeleteOld $item $log)
    Check 'old gone' (-not (Test-Path (Get-OldPath $item)))
    Check 'restore' (Invoke-RestoreItem $item $log)
    Check 'real dir back' ((Test-Path $src) -and -not (Test-Link $src))
    Check 'content intact' (((Get-FileCount $src) -eq 2) -and ((Get-Content (Join-Path $src 'a.txt')) -eq 'hello'))
    Check 'target cleaned' (-not (Test-Path (Join-Path $root 'ZaloData')))

    Remove-Tree $base | Out-Null
    $fail = 0
    foreach ($c in $checks) {
        if ($c.ok) { Write-Host "PASS $($c.name)" } else { Write-Host "FAIL $($c.name)"; $fail++ }
    }
    exit $fail
}

# ---------------------------------------------------------------- ui
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$form = New-Object Windows.Forms.Form
$form.Text = 'Zalo Mover'
$form.ClientSize = New-Object System.Drawing.Size(640, 540)
$form.StartPosition = 'CenterScreen'
$form.FormBorderStyle = 'FixedSingle'
$form.MaximizeBox = $false
$form.Font = New-Object System.Drawing.Font('Segoe UI', 9)

$lblInfo = New-Object Windows.Forms.Label
$lblInfo.SetBounds(14, 10, 612, 46)
$form.Controls.Add($lblInfo)

$lblPick = New-Object Windows.Forms.Label
$lblPick.Text = 'Chọn ổ đích:'
$lblPick.SetBounds(14, 66, 80, 22)
$form.Controls.Add($lblPick)

$cmb = New-Object Windows.Forms.ComboBox
$cmb.SetBounds(100, 64, 526, 24)
$cmb.DropDownStyle = 'DropDownList'
$form.Controls.Add($cmb)

$btnMove = New-Object Windows.Forms.Button
$btnMove.Text = 'Chuyển sang ổ mới'
$btnMove.SetBounds(14, 100, 190, 34)
$form.Controls.Add($btnMove)

$btnDelete = New-Object Windows.Forms.Button
$btnDelete.Text = 'Xoá bản cũ (-Old)'
$btnDelete.SetBounds(214, 100, 190, 34)
$form.Controls.Add($btnDelete)

$btnRestore = New-Object Windows.Forms.Button
$btnRestore.Text = 'Khôi phục về chỗ cũ'
$btnRestore.SetBounds(414, 100, 190, 34)
$form.Controls.Add($btnRestore)

$lblHint = New-Object Windows.Forms.Label
$lblHint.SetBounds(14, 144, 612, 40)
$lblHint.ForeColor = [System.Drawing.Color]::FromArgb(0, 90, 160)
$form.Controls.Add($lblHint)

$log = New-Object Windows.Forms.TextBox
$log.SetBounds(14, 190, 612, 336)
$log.Multiline = $true
$log.ReadOnly = $true
$log.ScrollBars = 'Vertical'
$log.BackColor = [System.Drawing.Color]::FromArgb(24, 24, 24)
$log.ForeColor = [System.Drawing.Color]::Gainsboro
$log.Font = New-Object System.Drawing.Font('Consolas', 9)
$form.Controls.Add($log)

$script:ZaloSeen = $false
$script:LogBox = $log

function Log([string]$msg) {
    $script:LogBox.AppendText(('[{0}] {1}' -f (Get-Date -Format 'HH:mm:ss'), $msg) + "`r`n")
    $script:LogBox.SelectionStart = $script:LogBox.TextLength
    $script:LogBox.ScrollToCaret()
    [Windows.Forms.Application]::DoEvents()
}

function Get-PresentItems { @($Items | Where-Object { (Test-Path -LiteralPath $_.Path) -or (Test-Path -LiteralPath (Get-OldPath $_)) }) }
function Get-LinkedItems { @($Items | Where-Object { Test-Link $_.Path }) }
function Get-OldRemaining { @($Items | Where-Object { Test-Path -LiteralPath (Get-OldPath $_) }) }

function Update-State {
    $present = Get-PresentItems
    $linked = Get-LinkedItems
    $olds = Get-OldRemaining
    $zalo = Get-Process Zalo -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle }

    if ($linked.Count -gt 0 -and $zalo -and -not $script:ZaloSeen) {
        $script:ZaloSeen = $true
        Log 'Zalo đang chạy được từ vị trí mới.'
    }

    $names = ($present | ForEach-Object { $_.Name }) -join ', '
    $where = ''
    if ($linked.Count -gt 0) { $where = Get-LinkTarget $linked[0].Path }
    $whereTxt = if ($where) { "Đang lưu tại: $where" } else { 'Đang lưu tại ổ C (mặc định).' }
    $lblInfo.Text = "Tìm thấy $($present.Count)/5 thư mục Zalo: $names`r`n$whereTxt"

    $btnMove.Enabled = ($present.Count -gt 0) -and ($linked.Count -eq 0) -and ($cmb.SelectedIndex -ge 0)
    $btnDelete.Enabled = ($linked.Count -gt 0) -and ($olds.Count -gt 0) -and $script:ZaloSeen
    $btnRestore.Enabled = ($linked.Count -gt 0)

    if ($linked.Count -gt 0 -and $olds.Count -gt 0 -and -not $script:ZaloSeen) {
        $lblHint.Text = 'Bước 2: mở Zalo, đăng nhập, kiểm tra tin nhắn và file. Khi Zalo hiện cửa sổ bình thường, nút "Xoá bản cũ" sẽ bật.'
    }
    elseif ($linked.Count -gt 0 -and $olds.Count -gt 0 -and $script:ZaloSeen) {
        $lblHint.Text = 'Zalo đã chạy được từ vị trí mới. Bấm "Xoá bản cũ (-Old)" để giải phóng ổ C. Xoá xong thì mở Zalo dùng bình thường.'
    }
    elseif ($linked.Count -gt 0 -and $olds.Count -eq 0) {
        $lblHint.Text = 'Đã chuyển xong, không còn bản cũ. Nếu cần quay lại ổ C thì bấm "Khôi phục về chỗ cũ".'
    }
    elseif ($olds.Count -gt 0 -and $linked.Count -eq 0) {
        $lblHint.Text = 'Có bản cũ (-Old) sót lại trên ổ C và Zalo chưa có liên kết. Bấm "Khôi phục về chỗ cũ" để trả lại.'
    }
    else {
        $lblHint.Text = 'Chọn ổ đích rồi bấm "Chuyển sang ổ mới". Tool tự tắt Zalo, sao chép, đối chiếu số file rồi mới tạo liên kết — không xoá gì trước khi Zalo chạy ổn định.'
    }
}

function Confirm-ZaloClosed {
    $p = Get-Process Zalo -ErrorAction SilentlyContinue
    if (-not $p) { return $true }
    $r = [Windows.Forms.MessageBox]::Show(
        "Zalo đang chạy. Tool sẽ tắt Zalo để làm việc an toàn. Tiếp tục?",
        'Zalo đang chạy', 'YesNo', 'Warning')
    if ($r -ne 'Yes') { return $false }
    Stop-Process -Name Zalo -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 3
    return -not (Get-Process Zalo -ErrorAction SilentlyContinue)
}

$btnMove.Add_Click({
    try {
        if (-not (Confirm-ZaloClosed)) { Log 'Huỷ: Zalo vẫn đang chạy.'; return }
        $drive = ($cmb.SelectedItem -split ':')[0]
        $root = "${drive}:\Zalo"
        $present = @(Get-PresentItems | Where-Object { -not (Test-Link $_.Path) })
        $needBytes = 0
        foreach ($it in $present) { $needBytes += (Get-DirBytes $it.Path) }
        $freeBytes = (Get-PSDrive -Name $drive).Free
        if ($freeBytes -lt ([int64]($needBytes * 1.1))) {
            Log ("LỖI: ổ {0}: còn {1} GB, cần ít nhất {2} GB." -f $drive, [math]::Round($freeBytes / 1GB, 1), [math]::Round($needBytes * 1.1 / 1GB, 1))
            return
        }
        New-Item -ItemType Directory -Path $root -Force | Out-Null
        Log "Bắt đầu chuyển sang $root ..."
        foreach ($it in $present) {
            $ok = Invoke-MoveItem $it $root { param($m) Log $m }
            if (-not $ok) { Log 'Dừng: có lỗi. Các thư mục đã xong vẫn giữ nguyên liên kết, bản -Old còn để dự phòng.'; break }
        }
        $script:ZaloSeen = $false
        Log 'Bước 2: mở Zalo kiểm tra. Khi Zalo chạy được, nút "Xoá bản cũ (-Old)" sẽ bật.'
    }
    catch { Log "LỖI: $($_.Exception.Message)" }
    Update-State
})

$btnDelete.Add_Click({
    try {
        $olds = Get-OldRemaining
        $r = [Windows.Forms.MessageBox]::Show(
            "Xoá vĩnh viễn $($olds.Count) thư mục -Old trên ổ C?`r`nChỉ làm khi Zalo đã mở và dùng bình thường.",
            'Xoá bản cũ', 'YesNo', 'Warning')
        if ($r -ne 'Yes') { return }
        Log 'Đang xoá bản cũ (-Old) ...'
        foreach ($it in $olds) { Invoke-DeleteOld $it { param($m) Log $m } | Out-Null }
        Log 'Xong.'
    }
    catch { Log "LỖI: $($_.Exception.Message)" }
    Update-State
})

$btnRestore.Add_Click({
    try {
        if (-not (Confirm-ZaloClosed)) { Log 'Huỷ: Zalo vẫn đang chạy.'; return }
        $linked = Get-LinkedItems
        $r = [Windows.Forms.MessageBox]::Show(
            "Khôi phục Zalo về ổ C (gỡ liên kết, trả dữ liệu về chỗ cũ)?`r`nBản sao trên ổ kia sẽ bị xoá sau khi khôi phục xong.",
            'Khôi phục', 'YesNo', 'Warning')
        if ($r -ne 'Yes') { return }
        Log 'Đang khôi phục ...'
        foreach ($it in $linked) { Invoke-RestoreItem $it { param($m) Log $m } | Out-Null }
        Log 'Đã khôi phục. Mở Zalo thử.'
    }
    catch { Log "LỖI: $($_.Exception.Message)" }
    Update-State
})

$timer = New-Object Windows.Forms.Timer
$timer.Interval = 1000
$timer.Add_Tick({ Update-State })
$timer.Start()

$cmb.Add_SelectedIndexChanged({ Update-State })

$form.Add_Shown({
    $srcDrive = $env:SystemDrive.TrimEnd(':')
    foreach ($d in Get-PSDrive -PSProvider FileSystem | Where-Object { $_.Free -ne $null -and $_.Name -ne $srcDrive }) {
        if ($d.Free -lt 1GB) { continue }
        [void]$cmb.Items.Add(('{0}:  (trống {1} GB)' -f $d.Name, [math]::Round($d.Free / 1GB, 1)))
    }
    if ($cmb.Items.Count -gt 0) { $cmb.SelectedIndex = 0 }
    Log 'Sẵn sàng.'
    Update-State
})

[void]$form.ShowDialog()
