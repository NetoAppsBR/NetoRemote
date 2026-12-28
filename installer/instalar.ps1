#Requires -Version 5.1
<#
.SYNOPSIS
  Instala ou atualiza o NetoRemote no Windows 10/11 sem perder configurações.
  - Instala .NET 10 SDK via winget se faltar.
  - Compila self-contained (win-x64) e instala em %LOCALAPPDATA%\Programs\NetoRemote.
  - Copia a extensão do navegador para %LOCALAPPDATA%\Programs\NetoRemote\extension.
  - Ativa início automático no logon do usuário (HKCU Run, nunca Serviço do Windows).
  - Cria atalho no Menu Iniciar do usuário para o NetoRemote aparecer na busca do Windows.
  - Libera apenas a porta do celular no Firewall do Windows para Redes Privadas (Wi-Fi da casa).
#>

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$RepoRoot   = Split-Path -Parent $PSScriptRoot
$InstallDir = Join-Path $env:LOCALAPPDATA 'Programs\NetoRemote'
$DataDir    = Join-Path $env:LOCALAPPDATA 'NetoRemote'
$PhonePort  = 47800
$LocalPort  = 47801
$FwRuleName = 'NetoRemote (Wi-Fi Local)'

function Refresh-Path {
    $env:Path = [System.Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' +
                [System.Environment]::GetEnvironmentVariable('Path', 'User')
}

function Test-IsAdmin {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

Write-Host '=== 1/6 Verificando dependencias ===' -ForegroundColor Cyan
Refresh-Path

$hasDotnet10 = $false
if (Get-Command dotnet -ErrorAction SilentlyContinue) {
    $sdks = dotnet --list-sdks 2>$null
    if ($sdks -match '^10\.') { $hasDotnet10 = $true }
}
if (-not $hasDotnet10) {
    Write-Host 'Instalando .NET 10 SDK via winget...'
    winget install --id Microsoft.DotNet.SDK.10 --exact --accept-package-agreements --accept-source-agreements --silent
    Refresh-Path
}

Write-Host '=== 2/6 Encerrando instancia anterior (preservando configuracoes) ===' -ForegroundColor Cyan
Get-Process -Name 'NetoRemote' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 600

Write-Host '=== 3/6 Compilando NetoRemote (self-contained win-x64) ===' -ForegroundColor Cyan
$publishTemp = Join-Path $env:TEMP ('NetoRemote_publish_' + [Guid]::NewGuid().ToString('N'))
$serverProj  = Join-Path $RepoRoot 'src\NetoRemote.Server\NetoRemote.Server.csproj'

dotnet publish $serverProj -c Release -r win-x64 --self-contained true -o $publishTemp --nologo
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o NetoRemote.' }

Write-Host "=== 4/6 Copiando arquivos para $InstallDir ===" -ForegroundColor Cyan
New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
New-Item -ItemType Directory -Path $DataDir -Force | Out-Null

Copy-Item -Path (Join-Path $publishTemp '*') -Destination $InstallDir -Recurse -Force
Remove-Item -Path $publishTemp -Recurse -Force -ErrorAction SilentlyContinue

# Copia extensão do navegador para caminho fixo (não muda de lugar entre atualizações)
$extSrc = Join-Path $RepoRoot 'extension'
$extDst = Join-Path $InstallDir 'extension'
if (Test-Path $extDst) { Remove-Item -Path $extDst -Recurse -Force }
Copy-Item -Path $extSrc -Destination $extDst -Recurse -Force
if (Test-Path (Join-Path $extDst 'tests')) {
    Remove-Item -Path (Join-Path $extDst 'tests') -Recurse -Force
}

Write-Host '=== 5/6 Ativando inicio automatico no Windows (logon do usuario) ===' -ForegroundColor Cyan
$exePath = Join-Path $InstallDir 'NetoRemote.exe'
$runKey  = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
Set-ItemProperty -Path $runKey -Name 'NetoRemote' -Value "`"$exePath`""

# Cria atalho no Menu Iniciar do usuário para aparecer como aplicativo na busca do Windows
try {
    $startMenuDir = [Environment]::GetFolderPath('Programs')
    $shortcutPath = Join-Path $startMenuDir 'NetoRemote.lnk'
    $icoPath      = Join-Path $InstallDir 'Assets\netoremote.ico'
    $wshShell     = New-Object -ComObject WScript.Shell
    $shortcut     = $wshShell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath       = $exePath
    $shortcut.Arguments        = '--open-panel'
    $shortcut.WorkingDirectory = $InstallDir
    $shortcut.Description      = 'NetoRemote - Mouse e controle remoto local'
    if (Test-Path $icoPath) {
        $shortcut.IconLocation = "$icoPath,0"
    } else {
        $shortcut.IconLocation = "$exePath,0"
    }
    $shortcut.Save()
    Write-Host 'Atalho criado no Menu Iniciar.' -ForegroundColor Green
} catch {
    Write-Warning "Nao foi possivel criar o atalho no Menu Iniciar ($($_.Exception.Message))."
}

# Lê porta configurada caso o config.json já exista
$configPath = Join-Path $DataDir 'config.json'
if (Test-Path $configPath) {
    try {
        $cfg = Get-Content -Raw $configPath | ConvertFrom-Json
        if ($cfg.PhonePort) { $PhonePort = [int]$cfg.PhonePort }
        if ($cfg.LocalPort) { $LocalPort = [int]$cfg.LocalPort }
    } catch {}
}

Write-Host '=== 6/6 Liberando Wi-Fi local no Firewall do Windows (somente Rede Privada) ===' -ForegroundColor Cyan
$fwScript = @"
netsh advfirewall firewall delete rule name="$FwRuleName" >`$null 2>&1
netsh advfirewall firewall add rule name="$FwRuleName" dir=in action=allow protocol=TCP localport=$PhonePort program="$exePath" profile=private enable=yes | Out-Null
"@

try {
    if (Test-IsAdmin) {
        Invoke-Expression $fwScript
    } else {
        Write-Host 'Solicitando permissao de administrador apenas para liberar a porta do Wi-Fi no Firewall do Windows...' -ForegroundColor Yellow
        $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($fwScript))
        Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-EncodedCommand', $encoded) -Verb RunAs -Wait
    }
    Write-Host "Firewall configurado: porta TCP $PhonePort liberada apenas para Rede Privada." -ForegroundColor Green
} catch {
    Write-Warning "Nao foi possivel configurar o Firewall automaticamente ($($_.Exception.Message)). Voce pode liberar o NetoRemote quando o Windows perguntar."
}

# Avisa se a rede com internet do Windows estiver como Publica
try {
    $publicInternet = @(Get-NetConnectionProfile -ErrorAction Stop | Where-Object { $_.NetworkCategory -eq 'Public' -and $_.IPv4Connectivity -eq 'Internet' })
    if ($publicInternet.Count -gt 0) {
        Write-Host ''
        Write-Warning 'Atencao: a sua rede do Windows esta marcada como "Publica". Se o celular nao abrir o QR Code pelo Wi-Fi, abra Configuracoes -> Rede e internet -> mude o perfil da sua rede de casa para "Rede Privada".'
    }
} catch {}

Write-Host ''
Write-Host 'Iniciando NetoRemote na bandeja do Windows...' -ForegroundColor Green
Start-Process -FilePath $exePath
Write-Host ''
Write-Host 'Tudo pronto! O icone do NetoRemote apareceu perto do relogio do Windows.' -ForegroundColor Green
Write-Host 'Conecte o celular no mesmo Wi-Fi, clique com o botao direito no icone -> Parear celular e leia o QR Code.' -ForegroundColor Cyan
Write-Host "Pasta da extensao para carregar no navegador: $extDst" -ForegroundColor Yellow
