#Requires -Version 5.1
<#
.SYNOPSIS
  Instala ou atualiza o NetoRemote no Windows 11 sem perder configurações.
  - Instala dependências (.NET 10 SDK e Tailscale) via winget se faltarem.
  - Compila self-contained (win-x64) e instala em %LOCALAPPDATA%\Programs\NetoRemote.
  - Copia a extensão do navegador para %LOCALAPPDATA%\Programs\NetoRemote\extension.
  - Ativa início automático no logon do usuário (HKCU Run, nunca Serviço do Windows).
  - Configura tailscale serve (sem sobrescrever porta 443 se já ocupada por outro serviço; NUNCA usa Funnel).
#>

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$RepoRoot   = Split-Path -Parent $PSScriptRoot
$InstallDir = Join-Path $env:LOCALAPPDATA 'Programs\NetoRemote'
$DataDir    = Join-Path $env:LOCALAPPDATA 'NetoRemote'
$PhonePort  = 47800
$LocalPort  = 47801

function Refresh-Path {
    $env:Path = [System.Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' +
                [System.Environment]::GetEnvironmentVariable('Path', 'User')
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

if (-not (Get-Command tailscale -ErrorAction SilentlyContinue)) {
    Write-Host 'Instalando Tailscale via winget...'
    winget install --id Tailscale.Tailscale --exact --accept-package-agreements --accept-source-agreements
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

# Lê porta configurada caso o config.json já exista
$configPath = Join-Path $DataDir 'config.json'
if (Test-Path $configPath) {
    try {
        $cfg = Get-Content -Raw $configPath | ConvertFrom-Json
        if ($cfg.PhonePort) { $PhonePort = [int]$cfg.PhonePort }
        if ($cfg.LocalPort) { $LocalPort = [int]$cfg.LocalPort }
    } catch {}
}

Write-Host '=== 6/6 Configurando HTTPS via Tailscale Serve (nunca Funnel) ===' -ForegroundColor Cyan
$serveHttpsPort = 443
if (Get-Command tailscale -ErrorAction SilentlyContinue) {
    $tsStatus = tailscale status --json 2>$null
    if ($LASTEXITCODE -eq 0 -and $tsStatus -match '"BackendState"\s*:\s*"Running"') {
        $serveStatus = (tailscale serve status 2>&1) -join "`n"
        $port443InUseByOther = ($serveStatus -match 'https://[^:\s]+(\s|$)' -or $serveStatus -match ':443') -and ($serveStatus -notmatch "127\.0\.0\.1:$PhonePort" -and $serveStatus -notmatch "localhost:$PhonePort")
        if ($port443InUseByOther) {
            $serveHttpsPort = 8443
            Write-Warning "A porta HTTPS 443 do Tailscale ja esta em uso por outro servico. Usando porta $serveHttpsPort para nao sobrescrever!"
        }

        $serveArgs = @('serve', '--bg', "--https=$serveHttpsPort", "http://127.0.0.1:$PhonePort")
        & tailscale @serveArgs 2>$null
        if ($LASTEXITCODE -ne 0) {
            Write-Host 'Solicitando permissao de administrador apenas para configurar o tailscale serve...' -ForegroundColor Yellow
            Start-Process -FilePath 'tailscale' -ArgumentList $serveArgs -Verb RunAs -Wait
        }

        Set-Content -Path (Join-Path $DataDir 'serve-port.txt') -Value $serveHttpsPort -Encoding Ascii
        Write-Host "Tailscale Serve configurado na porta HTTPS $serveHttpsPort -> 127.0.0.1:$PhonePort" -ForegroundColor Green
    } else {
        Write-Warning 'Tailscale esta instalado, mas voce ainda nao fez login. Depois de entrar no Tailscale, rode este instalador de novo para ativar o HTTPS automatico.'
    }
}

Write-Host 'Iniciando NetoRemote na bandeja do Windows...' -ForegroundColor Green
Start-Process -FilePath $exePath
Write-Host ''
Write-Host 'Tudo pronto! O icone do NetoRemote apareceu perto do relogio do Windows.' -ForegroundColor Green
Write-Host "Pasta da extensao para carregar no Brave: $extDst" -ForegroundColor Yellow
