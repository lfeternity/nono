#requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('Configure','ConfigureZhihu','Start','Status','Stop')]
    [string] $Action = 'Configure',
    [string] $NodePath,
    [switch] $KeepEndpoint
)

$ErrorActionPreference = 'Stop'
$base = 'http://127.0.0.1:8787'
$state = Join-Path $env:LOCALAPPDATA 'NoNoStandalone\HotspotsGateway'
$settings = Join-Path $env:APPDATA 'NoNoStandalone\hotspots'
$endpoint = Join-Path $settings 'gateway.txt'
$originalEndpoint = Join-Path $state 'previous-gateway.txt'
$encryptedKey = Join-Path $state 'qianfan-user.dpapi'
$encryptedZhihu = Join-Path $state 'zhihu-user.dpapi'
$pidFile = Join-Path $state 'gateway.pid'
$statusFile = Join-Path $state 'status.json'
$entry = Join-Path $state 'server.mjs'
$utf8 = [System.Text.UTF8Encoding]::new($false)

function Write-State([string] $Result, [int] $Count = 0) {
    New-Item -ItemType Directory -Force -Path $state | Out-Null
    [pscustomobject]@{ status = $Result; items = $Count; time = [DateTimeOffset]::UtcNow.ToString('O') } |
        ConvertTo-Json -Compress | Set-Content -LiteralPath $statusFile -Encoding utf8
}

function Get-ManagedGateway {
    if (-not (Test-Path -LiteralPath $pidFile)) { return }
    $nodeId = 0
    if (-not [int]::TryParse((Get-Content -LiteralPath $pidFile -Raw).Trim(), [ref]$nodeId)) { return }
    $owner = Get-CimInstance -ClassName Win32_Process -Filter "ProcessId = $nodeId" -ErrorAction SilentlyContinue
    $expected = [regex]::Escape($entry)
    if ($owner -and $owner.Name -ieq 'node.exe' -and $owner.CommandLine -and
        $owner.CommandLine -match ('^\s*(?:"[^"]+"|\S+)\s+(?:"' + $expected + '"|' + $expected + ')(?:\s|$)')) {
        Get-Process -Id $nodeId -ErrorAction SilentlyContinue
    }
}

function Stop-ManagedGateway([switch] $OnlyManaged) {
    $managed = Get-ManagedGateway
    if ($managed) {
        try {
            if (-not $managed.HasExited) { $managed.Kill() }
            if (-not $managed.WaitForExit(5000)) { throw 'NoNo gateway did not stop.' }
        } finally { $managed.Dispose() }
    } elseif ($OnlyManaged -and (Get-NetTCPConnection -State Listen -LocalPort 8787 -ErrorAction SilentlyContinue)) {
        throw 'NoNo did not start the listener on the gateway port.'
    }
    if (Test-Path -LiteralPath $pidFile) { Remove-Item -LiteralPath $pidFile }
}

function Read-KeyFromWindow([bool] $ForZhihu = $false) {
    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -AssemblyName System.Drawing
    if (-not ('NoNoCredentialWindow' -as [type])) {
        Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class NoNoCredentialWindow {
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd, int command);
}
'@
    }
    $form = [Windows.Forms.Form]::new()
    $form.Text = if ($ForZhihu) { 'NoNo · 知乎热榜配置' } else { 'NoNo · 百度千帆配置' }
    $form.StartPosition = [Windows.Forms.FormStartPosition]::CenterScreen
    $form.FormBorderStyle = [Windows.Forms.FormBorderStyle]::FixedDialog
    $form.MaximizeBox = $false
    $form.MinimizeBox = $false
    $form.TopMost = $true
    $form.ClientSize = [Drawing.Size]::new(490, 152)
    $font = [Drawing.Font]::new('Microsoft YaHei UI', 9)
    $form.Font = $font
    $label = [Windows.Forms.Label]::new()
    $label.SetBounds(16, 14, 452, 44)
    $label.Text = if ($ForZhihu) {
        '填入知乎数据开放平台个人中心的 Access Secret。仅向知乎官方热榜接口发送，不写入 NoNo 安装包。'
    } else {
        '填入已开通网页搜索权限的百度千帆 Key。密钥只保存在当前 Windows 用户下，不写入 NoNo 安装包。'
    }
    $box = [Windows.Forms.TextBox]::new()
    $box.SetBounds(16, 61, 452, 27)
    $box.UseSystemPasswordChar = $true
    $ok = [Windows.Forms.Button]::new()
    $ok.SetBounds(274, 103, 96, 30)
    $ok.Text = '验证并应用'
    $ok.DialogResult = [Windows.Forms.DialogResult]::OK
    $cancel = [Windows.Forms.Button]::new()
    $cancel.SetBounds(377, 103, 91, 30)
    $cancel.Text = '取消'
    $cancel.DialogResult = [Windows.Forms.DialogResult]::Cancel
    $form.Controls.AddRange(@($label, $box, $ok, $cancel))
    $form.AcceptButton = $ok
    $form.CancelButton = $cancel
    $form.Add_Shown({ [void] [NoNoCredentialWindow]::ShowWindow($form.Handle, 5); [void] $box.Focus() })
    try {
        if ($form.ShowDialog() -ne [Windows.Forms.DialogResult]::OK -or
            [string]::IsNullOrWhiteSpace($box.Text)) { return }
        ConvertTo-SecureString -String $box.Text.Trim() -AsPlainText -Force
    } finally {
        $box.Clear()
        $form.Dispose()
        $font.Dispose()
    }
}

function Set-Bytes([string] $Path, [byte[]] $Bytes) {
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Path) | Out-Null
    $pending = $Path + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
    try {
        [IO.File]::WriteAllBytes($pending, $Bytes)
        if (Test-Path -LiteralPath $Path) { [IO.File]::Replace($pending, $Path, [NullString]::Value) }
        else { [IO.File]::Move($pending, $Path) }
    } finally {
        if (Test-Path -LiteralPath $pending) { Remove-Item -LiteralPath $pending }
    }
}

function Start-GatewayNode([string] $Runtime, [Security.SecureString] $Baidu,
    [Security.SecureString] $Zhihu, [string] $Probe = '') {
    $start = [Diagnostics.ProcessStartInfo]::new()
    $start.FileName = $node
    $start.Arguments = '"' + $Runtime + '"'
    if ($Probe) { $start.Arguments += ' --probe-provider ' + $Probe }
    $start.WorkingDirectory = Split-Path -Parent $Runtime
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
    $environment = $start.EnvironmentVariables
    $environment['HOST'] = '127.0.0.1'
    $environment['PORT'] = '8787'
    $baiduPtr = [IntPtr]::Zero
    $zhihuPtr = [IntPtr]::Zero
    try {
        $environment.Remove('QIANFAN_API_KEY')
        $environment.Remove('ZHIHU_ACCESS_SECRET')
        if ($Baidu) {
            $baiduPtr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Baidu)
            $environment['QIANFAN_API_KEY'] = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($baiduPtr)
        }
        if ($Zhihu) {
            $zhihuPtr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Zhihu)
            $environment['ZHIHU_ACCESS_SECRET'] = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($zhihuPtr)
        }
        [Diagnostics.Process]::Start($start)
    } finally {
        $environment.Remove('QIANFAN_API_KEY')
        $environment.Remove('ZHIHU_ACCESS_SECRET')
        if ($baiduPtr -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($baiduPtr) }
        if ($zhihuPtr -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($zhihuPtr) }
    }
}

function Get-GatewayHealth {
    $request = [Net.WebRequest]::Create("$base/healthz")
    $request.Proxy = $null
    $request.AllowAutoRedirect = $false
    $request.Timeout = 2000
    $request.ReadWriteTimeout = 2000
    $response = $request.GetResponse()
    try {
        if ([int]$response.StatusCode -ne 200) { return }
        $reader = [IO.StreamReader]::new($response.GetResponseStream())
        try { ConvertFrom-Json -InputObject ($reader.ReadToEnd()) }
        finally { $reader.Dispose() }
    } finally { $response.Dispose() }
}

function Set-Endpoint {
    New-Item -ItemType Directory -Force -Path $settings | Out-Null
    $temporary = Join-Path $settings ('gateway-' + [Guid]::NewGuid().ToString('N') + '.tmp')
    [IO.File]::WriteAllText($temporary, $base + '/', $utf8)
    try {
        if (Test-Path -LiteralPath $endpoint) {
            if ((Get-Content -LiteralPath $endpoint -Raw).Trim() -ne "$base/" -and
                -not (Test-Path -LiteralPath $originalEndpoint)) {
                Copy-Item -LiteralPath $endpoint -Destination $originalEndpoint
            }
            [IO.File]::Replace($temporary, $endpoint, [NullString]::Value)
        } else {
            [IO.File]::Move($temporary, $endpoint)
        }
    } finally {
        if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary }
    }
}

if ($Action -eq 'Status') {
    if (Test-Path -LiteralPath $statusFile) { Get-Content -LiteralPath $statusFile -Raw }
    $process = Get-ManagedGateway
    "LOCAL_GATEWAY_MANAGED_RUNNING=$([bool]$process)"
    "NONO_LOCAL_URL_APPLIED=$([bool]((Test-Path -LiteralPath $endpoint) -and
        (Get-Content -LiteralPath $endpoint -Raw).Trim() -eq "$base/"))"
    return
}

$oldBaidu = $null
$oldZhihu = $null
$candidate = $null
$child = $null
$mutated = $false
$backup = @{}
$oldProcess = $null
$guard = [Threading.Mutex]::new($false, 'Local\NoNoStandalone-HotspotGatewayEdit')
$locked = $false
try {
    try { $locked = $guard.WaitOne(0) } catch [Threading.AbandonedMutexException] { $locked = $true }
    if (-not $locked) { throw 'A local gateway update is already in progress.' }
    if ($Action -eq 'Stop') {
        Stop-ManagedGateway -OnlyManaged:$KeepEndpoint
        if (-not $KeepEndpoint -and (Test-Path -LiteralPath $endpoint) -and
            (Get-Content -LiteralPath $endpoint -Raw).Trim() -eq "$base/") {
            if (Test-Path -LiteralPath $originalEndpoint) {
                Copy-Item -LiteralPath $originalEndpoint -Destination $endpoint -Force
                Remove-Item -LiteralPath $originalEndpoint
            } else {
                Remove-Item -LiteralPath $endpoint
            }
        }
        Write-State 'stopped'
        "LOCAL_GATEWAY_STOPPED=True"
        return
    }
    $source = if ($Action -eq 'Configure') { 'baidu' } elseif ($Action -eq 'ConfigureZhihu') { 'zhihu' } else { '' }
    $node = if ($NodePath) { (Get-Item -LiteralPath $NodePath).FullName }
        else { (Get-Command node -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source }
    $bundle = Join-Path $PSScriptRoot 'server.mjs'
    if (-not (Test-Path -LiteralPath $bundle -PathType Leaf)) { throw 'Gateway module is missing.' }
    if (Test-Path -LiteralPath $encryptedKey) {
        $oldBaidu = ConvertTo-SecureString ((Get-Content -LiteralPath $encryptedKey -Raw).Trim())
    }
    if (Test-Path -LiteralPath $encryptedZhihu) {
        $oldZhihu = ConvertTo-SecureString ((Get-Content -LiteralPath $encryptedZhihu -Raw).Trim())
    }
    $baidu = $oldBaidu
    $zhihu = $oldZhihu
    if ($source) {
        $candidate = Read-KeyFromWindow ($source -eq 'zhihu')
        if (-not $candidate) { exit 2 }
        if ($source -eq 'baidu') { $baidu = $candidate } else { $zhihu = $candidate }
        $probe = Start-GatewayNode $bundle $baidu $zhihu $source
        try {
            if (-not $probe.WaitForExit(12000)) { $probe.Kill(); $probe.WaitForExit(); exit 3 }
            if ($probe.ExitCode -ne 0) { exit 3 }
        } finally { $probe.Dispose() }
    }
    if (-not $baidu -and -not $zhihu) { throw 'Configure a provider first.' }
    $oldProcess = Get-ManagedGateway
    $oldExecutable = if ($oldProcess) { $oldProcess.Path } else { $null }
    $listeners = Get-NetTCPConnection -State Listen -LocalPort 8787 -ErrorAction SilentlyContinue
    if ($listeners | Where-Object { -not $oldProcess -or $_.OwningProcess -ne $oldProcess.Id }) {
        throw 'Local port 8787 is already in use.'
    }
    foreach ($file in @($entry, $endpoint, $originalEndpoint, $encryptedKey, $encryptedZhihu)) {
        $backup[$file] = if (Test-Path -LiteralPath $file) { ,([IO.File]::ReadAllBytes($file)) } else { $null }
    }
    New-Item -ItemType Directory -Force -Path $state | Out-Null
    $mutated = $true
    Stop-ManagedGateway
    Set-Bytes $entry ([IO.File]::ReadAllBytes($bundle))
    $child = Start-GatewayNode $entry $baidu $zhihu
    [IO.File]::WriteAllText($pidFile, [string]$child.Id, $utf8)
    $ready = $false
    for ($n = 0; $n -lt 20 -and -not $child.HasExited; $n++) {
        try {
            $health = Get-GatewayHealth
            if ($health.status -eq 'ok' -and -not $child.HasExited -and
                (-not $baidu -or $health.configured.baidu) -and (-not $zhihu -or $health.configured.zhihu)) {
                $ready = $true; break
            }
        } catch { Start-Sleep -Milliseconds 150 }
    }
    if (-not $ready) { Write-State 'gateway-start-failed'; throw 'Local gateway did not become ready.' }
    if ($source) {
        $credentialPath = if ($source -eq 'baidu') { $encryptedKey } else { $encryptedZhihu }
        Set-Bytes $credentialPath ($utf8.GetBytes((ConvertFrom-SecureString $candidate)))
    }
    Set-Endpoint
    Write-State $(if ($source) { "applied-$source" } else { 'running' })
    "LOCAL_GATEWAY_READY=True"
} catch {
    if ($mutated) {
        if ($child -and -not $child.HasExited) { $child.Kill(); $null = $child.WaitForExit(5000) }
        if (Test-Path -LiteralPath $pidFile) { Remove-Item -LiteralPath $pidFile }
        foreach ($file in $backup.Keys) {
            if ($null -ne $backup[$file]) { Set-Bytes $file $backup[$file] }
            elseif (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
        }
        if ($oldProcess -and -not $oldProcess.HasExited) {
            [IO.File]::WriteAllText($pidFile, [string]$oldProcess.Id, $utf8)
        } elseif ($oldExecutable -and (Test-Path -LiteralPath $entry)) {
            $node = $oldExecutable
            $restored = Start-GatewayNode $entry $oldBaidu $oldZhihu
            [IO.File]::WriteAllText($pidFile, [string]$restored.Id, $utf8)
            $restored.Dispose()
        }
    }
    throw
} finally {
    if ($child) { $child.Dispose() }
    if ($oldProcess) { $oldProcess.Dispose() }
    if ($candidate) { $candidate.Dispose() }
    if ($oldBaidu) { $oldBaidu.Dispose() }
    if ($oldZhihu) { $oldZhihu.Dispose() }
    if ($locked) { $guard.ReleaseMutex() }
    $guard.Dispose()
}
