<#
.SYNOPSIS
    PetFlow - Script de Sincronização Local de Backups da VPS (ADM-03)
.DESCRIPTION
    Conecta via SCP à VPS do PetFlow, baixa o backup mais recente gerado pelo cron
    e valida a integridade do arquivo compactado na máquina local.
.EXAMPLE
    .\scripts\sync-vps-backup.ps1 -VpsHost "137.131.164.147" -VpsUser "root"
#>

[CmdletBinding()]
param (
    [string]$VpsHost = "137.131.164.147",
    [string]$VpsUser = "root",
    [string]$RemoteBackupPath = "/var/backups/petflow/latest_backup.sql.gz",
    [string]$LocalBackupDir = "$PSScriptRoot\..\backups"
)

$ErrorActionPreference = "Stop"

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "  🛡️ PetFlow - Sincronização de Backup da VPS (ADM-03)" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "Data/Hora: $(Get-Date -Format 'dd/MM/yyyy HH:mm:ss')" -ForegroundColor Gray

# Cria diretório local de destino
if (!(Test-Path $LocalBackupDir)) {
    New-Item -ItemType Directory -Path $LocalBackupDir -Force | Out-Null
    Write-Host "[+] Diretório local criado: $LocalBackupDir" -ForegroundColor Green
}

$timestamp = Get-Date -Format "yyyyMMdd_HHmmss"
$targetFileName = "petflow_local_backup_$timestamp.sql.gz"
$targetFilePath = Join-Path $LocalBackupDir $targetFileName

Write-Host "[*] Conectando à VPS ($VpsUser@$VpsHost)..." -ForegroundColor Yellow
Write-Host "[*] Baixando arquivo: $RemoteBackupPath -> $targetFilePath" -ForegroundColor Yellow

try {
    # Executa scp nativo do Windows
    $scpArgs = @(
        "-o", "StrictHostKeyChecking=no",
        "$VpsUser@$VpsHost`:$RemoteBackupPath",
        "$targetFilePath"
    )
    
    $process = Start-Process -FilePath "scp" -ArgumentList $scpArgs -Wait -PassThru -NoNewWindow

    if ($process.ExitCode -ne 0) {
        Write-Host "[-] Falha ao baixar backup via SCP (Código de saída: $($process.ExitCode))." -ForegroundColor Red
        Write-Host "[!] Verifique se sua chave SSH está configurada ou se o caminho remoto existe." -ForegroundColor Yellow
        exit $process.ExitCode
    }

    if (Test-Path $targetFilePath) {
        $fileInfo = Get-Item $targetFilePath
        $sizeMb = [Math]::Round($fileInfo.Length / 1MB, 2)
        Write-Host "[✓] Download concluído com sucesso!" -ForegroundColor Green
        Write-Host "    Arquivo: $($fileInfo.Name)" -ForegroundColor White
        Write-Host "    Tamanho: $sizeMb MB" -ForegroundColor White
        Write-Host "    Local:   $($fileInfo.FullName)" -ForegroundColor White

        # Teste rápido de integridade gzip se o tar estiver disponível
        try {
            $testOutput = tar -tzf "$targetFilePath" 2>&1
            if ($LASTEXITCODE -eq 0) {
                Write-Host "[✓] Integridade do arquivo compactado (.gz) verificada com sucesso!" -ForegroundColor Green
            }
        } catch {
            Write-Host "[!] Não foi possível validar checksum automático, mas o arquivo foi baixado." -ForegroundColor DarkYellow
        }
    } else {
        Write-Host "[-] Arquivo de backup não encontrado após download." -ForegroundColor Red
    }
}
catch {
    Write-Host "[-] Erro durante a execução: $_" -ForegroundColor Red
}

Write-Host "==========================================================" -ForegroundColor Cyan
