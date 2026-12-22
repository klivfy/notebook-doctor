#Requires -Version 7.0
<#
.SYNOPSIS
    Capture todas as screenshots necessárias para Notebook Doctor v1.1
    
.DESCRIPTION
    Script que automate a captura de screenshots em todas as abas,
    idiomas e temas (claro/escuro) em modo demo.
    
.PARAMETER Language
    Idioma: 'pt-BR', 'en-US', 'es-ES'
    
.PARAMETER TabName
    Aba a capturar: 'inicio', 'processos', 'limpeza', 'espaco', 'programas', 'inicializacao', 'historico', 'acoes', 'ajustes', 'sistema', 'configuracoes'
    
.PARAMETER Theme
    Tema: 'claro', 'escuro'
    
.EXAMPLE
    PS> .\capture-all-screenshots.ps1 -Language pt-BR -TabName programas -Theme claro
    Captura a aba Programas em português, tema claro
    
#>

param(
    [ValidateSet('pt-BR', 'en-US', 'es-ES')]
    [string]$Language = 'pt-BR',
    
    [ValidateSet('inicio', 'processos', 'limpeza', 'espaco', 'programas', 'inicializacao', 'historico', 'acoes', 'ajustes', 'sistema', 'configuracoes')]
    [string]$TabName = '',
    
    [ValidateSet('claro', 'escuro')]
    [string]$Theme = 'claro',
    
    [switch]$All
)

$ErrorActionPreference = 'Stop'

# Configurações
$appPath = "C:\Users\FlávioSantos\Documents\Projetos por Klivfy\Notebook Doctor\notebook-doctor\src\NotebookDoctor\bin\Release\net10.0-windows10.0.22000.0\NotebookDoctor.exe"
$screenshotDir = "C:\Users\FlávioSantos\Documents\Projetos por Klivfy\Notebook Doctor\notebook-doctor\packaging\store\vitrine\screenshots"
$tabNumberMap = @{
    'inicio'          = 0
    'processos'       = 1
    'limpeza'         = 2
    'espaco'          = 3
    'programas'       = 4
    'inicializacao'   = 5
    'historico'       = 6
    'acoes'           = 7
    'ajustes'         = 8
    'sistema'         = 9
    'configuracoes'   = 10
}

function Test-AppExists {
    if (-not (Test-Path $appPath)) {
        Write-Error "❌ App não encontrado em: $appPath"
        exit 1
    }
    Write-Host "✓ App encontrado: $appPath"
}

function Get-AppWindowHandle {
    param([int]$Timeout = 10)
    
    $start = Get-Date
    while ((Get-Date) - $start -lt [timespan]::FromSeconds($Timeout)) {
        $windows = Get-Process NotebookDoctor -ErrorAction SilentlyContinue
        if ($windows) {
            Start-Sleep -Milliseconds 500
            return $windows[0].MainWindowHandle
        }
        Start-Sleep -Milliseconds 100
    }
    
    Write-Error "⏱️ Timeout: App não abriu em $Timeout segundos"
    return $null
}

function Launch-AppInDemo {
    param(
        [string]$Lang,
        [string]$Theme
    )
    
    # Mapear tema para settings
    $themeValue = if ($Theme -eq 'escuro') { 'Dark' } else { 'Light' }
    
    Write-Host "🚀 Lançando app em modo demo..."
    Write-Host "   Idioma: $Lang"
    Write-Host "   Tema: $Theme"
    
    $proc = Start-Process -FilePath $appPath `
                         -ArgumentList "--demo", "--settings:LanguageCode=$Lang", "--settings:Theme=$themeValue" `
                         -PassThru -WindowStyle Maximized
    
    Write-Host "   PID: $($proc.Id)"
    
    # Aguardar janela abrir
    if (-not (Get-AppWindowHandle)) {
        $proc | Stop-Process -Force
        exit 1
    }
    
    return $proc
}

function Click-Tab {
    param([int]$TabIndex)
    
    # Usar pyautogui ou similar (ou manual)
    # Por enquanto, mensagem de instrução
    Write-Host "👉 Por favor, clique na aba #$TabIndex ($TabName) com o mouse"
    Write-Host "   Ou pressione Ctrl+Tab para avançar"
    
    Start-Sleep -Seconds 2
}

function Take-Screenshot {
    param(
        [string]$OutputPath
    )
    
    Write-Host "📸 Capturando screenshot..."
    
    # Usar ferramenta nativa do Windows
    # Opção 1: Use Print Screen (manual)
    # Opção 2: Use ferramenta de screenshot do Windows
    
    # Para automação, usar screenshot via PowerShell + Windows.Graphics
    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -AssemblyName System.Drawing
    
    # Capturar apenas a tela principal (não todo o desktop)
    $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bitmap = New-Object System.Drawing.Bitmap($screen.Width, $screen.Height)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen($screen.Location, [System.Drawing.Point]::Empty, $screen.Size)
    
    # Salvar
    $bitmap.Save($OutputPath)
    $graphics.Dispose()
    $bitmap.Dispose()
    
    Write-Host "✓ Screenshot salvo: $OutputPath"
}

function Main {
    Test-AppExists
    
    if ($All) {
        # Capturar todas as combinações
        $tabs = @('programas', 'acoes', 'inicio', 'processos', 'limpeza', 'espaco', 'inicializacao', 'historico', 'ajustes', 'sistema', 'configuracoes')
        $themes = @('claro', 'escuro')
        $languages = @('pt-BR', 'en-US', 'es-ES')
        
        foreach ($lang in $languages) {
            foreach ($tab in $tabs) {
                foreach ($thm in $themes) {
                    Write-Host ""
                    Write-Host "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━"
                    Write-Host "$lang — $tab — $thm"
                    Write-Host "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━"
                    
                    $proc = Launch-AppInDemo -Lang $lang -Theme $thm
                    Click-Tab -TabIndex $tabNumberMap[$tab]
                    
                    $filename = "Screenshot-$lang-$tab-$thm.png"
                    $outputPath = Join-Path $screenshotDir $lang $filename
                    
                    Take-Screenshot -OutputPath $outputPath
                    
                    $proc | Stop-Process -Force
                    Start-Sleep -Seconds 2
                }
            }
        }
        
        Write-Host ""
        Write-Host "✅ Todas as capturas concluídas!"
    } else {
        # Capturar apenas uma combinação
        if (-not $TabName) {
            Write-Error "❌ Especifique -TabName ou use -All"
            exit 1
        }
        
        $proc = Launch-AppInDemo -Lang $Language -Theme $Theme
        Click-Tab -TabIndex $tabNumberMap[$TabName]
        
        $filename = "Screenshot-$Language-$TabName-$Theme.png"
        $outputPath = Join-Path $screenshotDir $Language $filename
        
        Take-Screenshot -OutputPath $outputPath
        
        $proc | Stop-Process -Force
    }
}

# Executar
Main
