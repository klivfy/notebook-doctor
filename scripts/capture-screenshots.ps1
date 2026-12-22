#Requires -Version 5.0
<#
.SYNOPSIS
Captura screenshots de cada aba do Notebook Doctor em modo demo (claro e escuro)
e salva em packaging/store/vitrine/screenshots/{idioma}

.PARAMETER LanguageCode
Código do idioma: pt-BR (padrão), en-US, es-ES

.PARAMETER ThemeName
Tema: Light (padrão) ou Dark
#>

param(
    [ValidateSet('pt-BR', 'en-US', 'es-ES')]
    [string]$LanguageCode = 'pt-BR',
    
    [ValidateSet('Light', 'Dark')]
    [string]$ThemeName = 'Light'
)

$ErrorActionPreference = 'Stop'

# Caminhos
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$AppExe = Join-Path $ProjectRoot "src\NotebookDoctor\bin\Release\net10.0-windows10.0.22000.0\NotebookDoctor.exe"
$ParentRoot = Split-Path -Parent $ProjectRoot
$ScreenshotDir = Join-Path $ParentRoot "packaging\store\vitrine\screenshots\$LanguageCode"
$LogFile = Join-Path $ParentRoot "build-logs\screenshot-$(Get-Date -Format yyyyMMdd-HHmmss).log"

# Criar diretório de screenshots se não existir
if (-not (Test-Path $ScreenshotDir)) {
    New-Item -ItemType Directory -Path $ScreenshotDir -Force | Out-Null
}

# Garantir que o LogFile dir existe
$LogDir = Split-Path $LogFile
if (-not (Test-Path $LogDir)) {
    New-Item -ItemType Directory -Path $LogDir -Force | Out-Null
}

Write-Host "📸 Capturando screenshots do Notebook Doctor"
Write-Host "   Idioma: $LanguageCode"
Write-Host "   Tema: $ThemeName"
Write-Host "   Destino: $ScreenshotDir"
Write-Host ""

# Verificar se o executável existe
if (-not (Test-Path $AppExe)) {
    throw "Executável não encontrado: $AppExe`nCompile primeiro: dotnet build NotebookDoctor.sln -c Release"
}

# Abas e seus índices (0-based)
$Tabs = @(
    @{ Index = 0; Name = 'Início'; NameDisplay = 'inicio'; Light = $true; Dark = $true }
    @{ Index = 1; Name = 'Processos'; NameDisplay = 'processos'; Light = $true; Dark = $false }
    @{ Index = 2; Name = 'Limpeza'; NameDisplay = 'limpeza'; Light = $true; Dark = $false }
    @{ Index = 3; Name = 'Espaço'; NameDisplay = 'espaco'; Light = $true; Dark = $false }
    @{ Index = 4; Name = 'Programas'; NameDisplay = 'programas'; Light = $true; Dark = $false }
    @{ Index = 5; Name = 'Inicialização'; NameDisplay = 'inicializacao'; Light = $true; Dark = $true }
    @{ Index = 6; Name = 'Histórico'; NameDisplay = 'historico'; Light = $false; Dark = $true }
    @{ Index = 7; Name = 'Ações'; NameDisplay = 'acoes'; Light = $true; Dark = $false }
    @{ Index = 8; Name = 'Ajustes'; NameDisplay = 'ajustes'; Light = $true; Dark = $false }
    @{ Index = 9; Name = 'Sistema'; NameDisplay = 'sistema'; Light = $true; Dark = $false }
    @{ Index = 10; Name = 'Configurações'; NameDisplay = 'configuracoes'; Light = $true; Dark = $false }
)

# Inicializar Windows.Forms para captura
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

function Capture-Screenshot {
    param(
        [string]$OutputPath,
        [int]$TabIndex,
        [string]$ThemeName
    )
    
    # Ajustar tamanho padrão de captura (1920x1080)
    $ScreenWidth = 1920
    $ScreenHeight = 1080
    
    # Esperar app carregar
    Start-Sleep -Milliseconds 2000
    
    # Tirar captura
    $bitmap = New-Object System.Drawing.Bitmap($ScreenWidth, $ScreenHeight)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen(0, 0, 0, 0, $bitmap.Size)
    $graphics.Dispose()
    
    # Salvar
    $bitmap.Save($OutputPath)
    $bitmap.Dispose()
    
    Write-Host "✓ Capturado: $(Split-Path -Leaf $OutputPath)" -ForegroundColor Green
}

try {
    # Tentar capturar de cada aba
    foreach ($Tab in $Tabs) {
        # Verificar se este tema deve ser capturado para esta aba
        $ShouldCapture = if ($ThemeName -eq 'Light') { $Tab.Light } else { $Tab.Dark }
        
        if (-not $ShouldCapture) {
            Write-Host "⊘ Pulando: $($Tab.Name) ($ThemeName) — não é padrão"
            continue
        }
        
        # Nomes do arquivo
        $ThemeDisplay = $ThemeName -eq 'Light' ? 'claro' : 'escuro'
        $FileName = "{0:00}-{1}-{2}.png" -f ($Tab.Index + 1), $Tab.NameDisplay, $ThemeDisplay
        $OutputPath = Join-Path $ScreenshotDir $FileName
        
        # Iniciar app em modo demo, abrindo nesta aba
        Write-Host "→ Capturando: $($Tab.Name) ($ThemeDisplay)..." -NoNewline
        
        $proc = Start-Process $AppExe -ArgumentList "--demo --tab=$($Tab.Name.ToLower())" -PassThru -WindowStyle Normal
        
        try {
            # Capturar screenshot
            Capture-Screenshot -OutputPath $OutputPath -TabIndex $Tab.Index -ThemeName $ThemeName
        }
        finally {
            # Encerrar processo
            if ($proc -and -not $proc.HasExited) {
                Stop-Process -InputObject $proc -Force -ErrorAction SilentlyContinue
                Start-Sleep -Milliseconds 500
            }
        }
    }
    
    Write-Host ""
    Write-Host "✅ Capturas concluídas: $ScreenshotDir" -ForegroundColor Green
    Write-Host "   Idioma: $LanguageCode"
    Write-Host "   Tema: $ThemeName"
    
} catch {
    Write-Host ""
    Write-Host "❌ Erro: $_" -ForegroundColor Red
    exit 1
}
