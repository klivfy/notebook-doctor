<#
.SYNOPSIS
  Testa e publica os Workers da camada web (receptores, site legal/suporte e landing page).
.PARAMETER Servicos
  Lista de serviços a processar: receptores, site, landing (padrão: todos).
.PARAMETER ApenasTestar
  Executa apenas o build/verificação e os testes locais, sem chamar o wrangler deploy.
#>
[CmdletBinding()]
param(
    [ValidateSet('receptores', 'site', 'landing')]
    [string[]]$Servicos = @('receptores', 'site', 'landing'),
    [switch]$ApenasTestar
)

$ErrorActionPreference = 'Stop'
$raiz = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path

Write-Host '=== Validando camada web do Notebook Doctor ===' -ForegroundColor Cyan

if ($Servicos -contains 'site') {
    Write-Host '-> Sincronizando e testando hosting/site...'
    & node (Join-Path $raiz 'hosting/site/scripts/build.mjs')
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao construir hosting/site.' }
    & node --test (Join-Path $raiz 'hosting/site/test/site.test.js')
    if ($LASTEXITCODE -ne 0) { throw 'Testes de hosting/site falharam.' }
}

if ($Servicos -contains 'receptores') {
    Write-Host '-> Testando hosting/receptores...'
    & node --test (Join-Path $raiz 'hosting/receptores/test/receptores.test.js')
    if ($LASTEXITCODE -ne 0) { throw 'Testes de hosting/receptores falharam.' }
}

if ($ApenasTestar) {
    Write-Host 'Testes locais da camada web aprovados (modo -ApenasTestar).' -ForegroundColor Green
    exit 0
}

foreach ($srv in $Servicos) {
    $pasta = Join-Path $raiz "hosting/$srv"
    Write-Host "`n-> Publicando hosting/$srv via Wrangler..." -ForegroundColor Yellow
    Push-Location $pasta
    try {
        if (-not (Test-Path 'node_modules')) {
            & npm install
            if ($LASTEXITCODE -ne 0) { throw "npm install falhou em hosting/$srv." }
        }
        & npx wrangler deploy
        if ($LASTEXITCODE -ne 0) { throw "wrangler deploy falhou em hosting/$srv." }
    } finally {
        Pop-Location
    }
}

Write-Host "`nPublicação web concluída com sucesso." -ForegroundColor Green
