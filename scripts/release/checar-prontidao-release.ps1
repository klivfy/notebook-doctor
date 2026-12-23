<#
.SYNOPSIS
  Confere o que falta para a primeira release assinada (A50), submissão na Store e receptores em produção.
.DESCRIPTION
  Não lê o repositório de certificados do Windows. Só verifica arquivos do repo, testes locais da camada web,
  ferramentas no PATH e se os endereços públicos respondem. Saída em texto e código de saída:
  0 = tudo ok, 1 = bloqueios, 2 = avisos.
#>
param(
    [string]$Raiz = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path,
    [switch]$Offline
)

$ErrorActionPreference = 'Continue'
$bloqueios = [System.Collections.Generic.List[string]]::new()
$avisos = [System.Collections.Generic.List[string]]::new()

function Test-Url([string]$Url) {
    try {
        $r = Invoke-WebRequest -Uri $Url -Method Head -MaximumRedirection 5 -TimeoutSec 15 -UseBasicParsing
        return $r.StatusCode
    } catch {
        if ($_.Exception.Response) { return [int]$_.Exception.Response.StatusCode }
        return 0
    }
}

Write-Host "Raiz: $Raiz"

$pinned = Select-String -Path (Join-Path $Raiz 'src/NotebookDoctor.Core/PublisherSignature.cs') -Pattern 'PinnedKeys = Array\.Empty' -Quiet
if ($pinned) { $bloqueios.Add('PublisherSignature.PinnedKeys ainda vazio (canal direto A50) -- rode chave-publica.ps1 com o .cer da Klivfy e faca o commit.') }
else { Write-Host 'OK  PinnedKeys preenchido' }

$manifestPlaceholder = Select-String -Path (Join-Path $Raiz 'packaging/store/AppxManifest.xml') -Pattern 'REPLACE_WITH_PARTNER_CENTER_PUBLISHER_ID' -Quiet
if ($manifestPlaceholder) { $avisos.Add('AppxManifest.xml usa Publisher placeholder -- passe -PublisherId "CN=..." do Partner Center ao rodar empacotar-msix.ps1.') }
else { Write-Host 'OK  AppxManifest.xml com Publisher ID definido' }

$node = Get-Command node -ErrorAction SilentlyContinue
if ($node) {
    & node (Join-Path $Raiz 'hosting/site/scripts/build.mjs') --check *> $null
    if ($LASTEXITCODE -ne 0) { $bloqueios.Add('hosting/site fora de sincronia -- rode: node hosting/site/scripts/build.mjs') }
    else { Write-Host 'OK  hosting/site sincronizado' }
}

$iscc = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { $bloqueios.Add('Inno Setup 6 (ISCC.exe) nao encontrado -- winget install JRSoftware.InnoSetup') }
else { Write-Host "OK  Inno: $iscc" }

$signtool = Get-Command signtool.exe -ErrorAction SilentlyContinue
if (-not $signtool) {
    $signtoolPath = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\' } | Select-Object -First 1 -ExpandProperty FullName
    if ($signtoolPath) { Write-Host "OK  signtool: $signtoolPath (fora do PATH)" }
    else { $avisos.Add('signtool.exe não encontrado (Windows SDK). Necessário para gerar-release.ps1 assinar.') }
}
else { Write-Host "OK  signtool: $($signtool.Source)" }

if (-not $Offline) {
    $preprod = 'https://notebookdoctor-receptores.flaviosousa-11.workers.dev/notebookdoctor/avaliacao'
    try {
        $r = Invoke-WebRequest -Uri $preprod -Method Post -ContentType 'application/json; charset=utf-8' `
            -Body '{"app":"NotebookDoctor","versao":"1.1.0","idioma":"pt","nota":5}' -TimeoutSec 20 -UseBasicParsing
        if ($r.StatusCode -ge 200 -and $r.StatusCode -lt 300) { Write-Host "OK  pré-prod receptores ($($r.StatusCode))" }
    } catch {
        $code = 0
        if ($_.Exception.Response) { $code = [int]$_.Exception.Response.StatusCode }
        if ($code -eq 204 -or ($code -ge 200 -and $code -lt 300)) { Write-Host "OK  pré-prod receptores ($code)" }
        else { $avisos.Add("Pré-prod receptores indisponível ($code): $preprod") }
    }

    foreach ($u in @(
        'https://klivfy.com/suporte',
        'https://klivfy.com/privacidade',
        'https://klivfy.com/termos',
        'https://klivfy.com/pt-BR/privacidade',
        'https://klivfy.com/pt-BR/termos-de-uso',
        'https://klivfy.com/en-US/privacidade',
        'https://klivfy.com/en-US/termos-de-uso',
        'https://klivfy.com/es-ES/privacidade',
        'https://klivfy.com/es-ES/termos-de-uso',
        'https://klivfy.com/notebookdoctor/versao.json'
    )) {
        $code = Test-Url $u
        if ($code -ge 200 -and $code -lt 400) { Write-Host "OK  $u ($code)" }
        else { $bloqueios.Add("URL ainda não publica ($code): $u") }
    }

    foreach ($rota in @(
        @{ Url = 'https://klivfy.com/notebookdoctor/avaliacao'; Body = '{"app":"NotebookDoctor","versao":"1.1.0","idioma":"pt","nota":5}' },
        @{ Url = 'https://klivfy.com/notebookdoctor/estatisticas'; Body = '{"app":"NotebookDoctor","versao":"1.1.0","idioma":"pt","windows":"11","semana":"2026-W48","usos":{},"falhas":{}}' }
    )) {
        $u = $rota.Url
        try {
            $r = Invoke-WebRequest -Uri $u -Method Post -ContentType 'application/json; charset=utf-8' `
                -Body $rota.Body -TimeoutSec 20 -UseBasicParsing
            if ($r.StatusCode -ge 200 -and $r.StatusCode -lt 300) { Write-Host "OK  receptor $u ($($r.StatusCode))" }
            else { $bloqueios.Add("Receptor respondeu $($r.StatusCode): $u") }
        } catch {
            $code = 0
            if ($_.Exception.Response) { $code = [int]$_.Exception.Response.StatusCode }
            if ($code -eq 204 -or ($code -ge 200 -and $code -lt 300)) { Write-Host "OK  receptor $u ($code)" }
            else { $bloqueios.Add("Receptor indisponivel ($code): $u -- confira a regra da Vercel (hosting/receptores/LEIA-ME.md)") }
        }
    }
}

Write-Host ''
if ($bloqueios.Count) {
    Write-Host 'BLOQUEIOS:'
    $bloqueios | ForEach-Object { Write-Host " - $_" }
}
if ($avisos.Count) {
    Write-Host 'AVISOS:'
    $avisos | ForEach-Object { Write-Host " - $_" }
}

if ($bloqueios.Count) { exit 1 }
if ($avisos.Count) { exit 2 }
Write-Host 'Pronto para release assinada e receptores.'
exit 0
