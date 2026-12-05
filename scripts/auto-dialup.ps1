# ============================================================
#  Auto Dial-up / PPPoE Connect + Reconnect Script (Windows)
#  PC start hole connect korbe, connection drop hole abar connect korbe
# ============================================================

# ---------- SETTINGS (eigulo change korun) ----------
$ConnectionName = "Broadband Connection"   # Network Connections e apnar dial-up/PPPoE connection er naam
$Username       = "your_username"          # ISP username (saved credential use korte chaile "" rakhun)
$Password       = "your_password"          # ISP password (saved credential use korte chaile "" rakhun)
$CheckInterval  = 15                       # koto second por por check korbe
$PingHosts      = @("8.8.8.8", "1.1.1.1")  # internet ache kina bujhte ei host gulo ping korbe
$LogFile        = "$env:ProgramData\AutoDialup\autodialup.log"
# -----------------------------------------------------

New-Item -ItemType Directory -Force -Path (Split-Path $LogFile) | Out-Null

function Write-Log($msg) {
    $line = "{0}  {1}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $msg
    Add-Content -Path $LogFile -Value $line
    Write-Host $line
}

function Test-DialupActive {
    # rasdial (kono argument chara) active connection list dey
    $out = rasdial 2>&1 | Out-String
    return $out -match [regex]::Escape($ConnectionName)
}

function Test-Internet {
    foreach ($h in $PingHosts) {
        if (Test-Connection -ComputerName $h -Count 1 -Quiet -ErrorAction SilentlyContinue) { return $true }
    }
    return $false
}

function Connect-Dialup {
    Write-Log "Connecting to '$ConnectionName'..."
    if ($Username -ne "") {
        $out = rasdial "$ConnectionName" "$Username" "$Password" 2>&1 | Out-String
    } else {
        $out = rasdial "$ConnectionName" 2>&1 | Out-String
    }
    if ($LASTEXITCODE -eq 0) {
        Write-Log "Connected successfully."
    } else {
        Write-Log "Connect failed (code $LASTEXITCODE): $($out.Trim())"
    }
}

function Disconnect-Dialup {
    rasdial "$ConnectionName" /disconnect 2>&1 | Out-Null
    Write-Log "Disconnected '$ConnectionName'."
}

# Log file khub boro hoye gele (>2MB) clear kore dey
if ((Test-Path $LogFile) -and ((Get-Item $LogFile).Length -gt 2MB)) { Clear-Content $LogFile }

Write-Log "===== Auto Dial-up script started ====="
Start-Sleep -Seconds 10   # startup e network adapter ready hote ektu time dey

$failCount = 0
while ($true) {
    if (-not (Test-DialupActive)) {
        Write-Log "Connection not active."
        Connect-Dialup
        $failCount = 0
    }
    elseif (-not (Test-Internet)) {
        # connection "connected" dekhacche kintu internet nai (stuck session)
        $failCount++
        Write-Log "Connected but no internet (attempt $failCount/3)."
        if ($failCount -ge 3) {
            Disconnect-Dialup
            Start-Sleep -Seconds 5
            Connect-Dialup
            $failCount = 0
        }
    }
    else {
        $failCount = 0
    }
    Start-Sleep -Seconds $CheckInterval
}
