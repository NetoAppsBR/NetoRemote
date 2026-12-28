#Requires -Version 5.1
<#
.SYNOPSIS
  Remove o NetoRemote de forma limpa:
  - Encerra o app.
  - Remove início automático (HKCU Run) e tarefa agendada opcional (NetoRemote_AdminStart).
  - Remove o atalho do Menu Iniciar do usuário.
  - Remove a regra do Firewall do Windows criada pelo NetoRemote.
  - Limpa eventual vestígio antigo de versões anteriores com Tailscale (se existir serve-port.txt).
  - Remove a pasta instalada em %LOCALAPPDATA%\Programs\NetoRemote.
#>

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Continue'

$InstallDir = Join-Path $env:LOCALAPPDATA 'Programs\NetoRemote'
$DataDir    = Join-Path $env:LOCALAPPDATA 'NetoRemote'
$FwRuleName = 'NetoRemote (Wi-Fi Local)'

function Test-IsAdmin {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

Write-Host '=== Encerrando NetoRemote ===' -ForegroundColor Cyan
Get-Process -Name 'NetoRemote' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500

Write-Host '=== Removendo inicio automatico ===' -ForegroundColor Cyan
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
if (Get-ItemProperty -Path $runKey -Name 'NetoRemote' -ErrorAction SilentlyContinue) {
    Remove-ItemProperty -Path $runKey -Name 'NetoRemote' -ErrorAction SilentlyContinue
}

# Remove atalho do Menu Iniciar do usuário, se existir
$shortcutPath = Join-Path ([Environment]::GetFolderPath('Programs')) 'NetoRemote.lnk'
if (Test-Path $shortcutPath) {
    Remove-Item -Path $shortcutPath -Force -ErrorAction SilentlyContinue
}

# Remove tarefa agendada opcional de modo administrador, se existir
$taskExists = schtasks.exe /Query /TN "NetoRemote_AdminStart" 2>$null
if ($LASTEXITCODE -eq 0) {
    Write-Host 'Removendo tarefa agendada opcional NetoRemote_AdminStart...'
    Start-Process -FilePath 'schtasks.exe' -ArgumentList '/Delete /TN "NetoRemote_AdminStart" /F' -Verb RunAs -Wait
}

Write-Host '=== Removendo regra do Firewall do Windows ===' -ForegroundColor Cyan
$fwCheck = netsh advfirewall firewall show rule name="$FwRuleName" 2>$null
if ($LASTEXITCODE -eq 0) {
    if (Test-IsAdmin) {
        netsh advfirewall firewall delete rule name="$FwRuleName" | Out-Null
    } else {
        Start-Process -FilePath 'netsh.exe' -ArgumentList "advfirewall firewall delete rule name=`"$FwRuleName`"" -Verb RunAs -Wait
    }
    Write-Host "Regra '$FwRuleName' removida." -ForegroundColor Green
} else {
    Write-Host 'Nenhuma regra de firewall do NetoRemote encontrada.' -ForegroundColor Gray
}

# Limpeza segura de vestígio antigo caso o usuário tenha instalado uma versão anterior com Tailscale
$servePortFile = Join-Path $DataDir 'serve-port.txt'
if (Test-Path $servePortFile) {
    if (Get-Command tailscale -ErrorAction SilentlyContinue) {
        $raw = (Get-Content -Raw $servePortFile).Trim()
        if ($raw -match '^\d+$') {
            $servePort = [int]$raw
            # NUNCA usar tailscale serve reset (para nao afetar outros servicos do usuario!)
            $offArgs = @('serve', "--https=$servePort", 'off')
            & tailscale @offArgs 2>$null
            if ($LASTEXITCODE -ne 0) {
                Start-Process -FilePath 'tailscale' -ArgumentList $offArgs -Verb RunAs -Wait
            }
        }
    }
    Remove-Item -Path $servePortFile -Force -ErrorAction SilentlyContinue
}

Write-Host "=== Removendo arquivos instalados em $InstallDir ===" -ForegroundColor Cyan
if (Test-Path $InstallDir) {
    Remove-Item -Path $InstallDir -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host ''
Write-Host 'NetoRemote desinstalado com sucesso!' -ForegroundColor Green
Write-Host "Nota: suas configuracoes em $DataDir foram preservadas (apague a pasta manualmente se quiser remover tudo)." -ForegroundColor Yellow
