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
        # Sempre pelo package-lock.json: a versão e o hash de cada pacote são os que foram revisados
        & npm ci --ignore-scripts
        if ($LASTEXITCODE -ne 0) { throw "npm ci falhou em hosting/$srv." }
        & npx --no-install wrangler deploy
        if ($LASTEXITCODE -ne 0) { throw "wrangler deploy falhou em hosting/$srv." }
        if ($srv -eq 'receptores') {
            # Depois do deploy, porque na primeira publicação o Worker ainda não existe. Sem um segredo próprio, o resumo dos IPs do limite de envios usaria o valor padrão, que está no código público
            $segredos = & npx --no-install wrangler secret list
            if ($LASTEXITCODE -ne 0) { throw 'Não consegui ler os segredos dos receptores. Faça "npx wrangler login" e confira a conta.' }
            if (($segredos -join "`n") -notmatch '"RATE_LIMIT_SALT"') {
                Write-Host '   RATE_LIMIT_SALT não existe: criando um valor aleatório.'
                [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32)) | & npx --no-install wrangler secret put RATE_LIMIT_SALT
                if ($LASTEXITCODE -ne 0) { throw 'Não consegui gravar o RATE_LIMIT_SALT.' }
            }
        }
    } finally {
        Pop-Location
    }
}

Write-Host "`nPublicação web concluída com sucesso." -ForegroundColor Green
