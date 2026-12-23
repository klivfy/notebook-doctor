<#
.SYNOPSIS
  Gera, assina e confere os arquivos de uma versão do Notebook Doctor e escreve o versao.json (A50).
.DESCRIPTION
  1. Publica o app autocontido (x64 e arm64).
  2. Assina os executáveis, constrói o instalador com eles (installer\NotebookDoctor.iss, Inno Setup) e assina o instalador com signtool
     (SHA-256, carimbo de tempo RFC 3161), conferindo cada assinatura. O instalador é sempre construído aqui:
     assinar um arquivo pronto daria o nome da Klivfy a algo que ninguém conferiu.
  3. Confere que o app vai aceitar quem assinou: nome do certificado (PublisherSignature.Organizations), finalidade de assinatura de código
     e chave (PublisherSignature.PinnedKeys, quando a lista não está vazia).
  4. Calcula o SHA-256 do instalador JÁ ASSINADO (assinar muda o arquivo, então o hash vem depois) e escreve o versao.json.

  O app só instala se o hash do arquivo baixado bater com o do versao.json, a assinatura for válida e o certificado for da Klivfy.
  Este script NÃO envia nada ao site: publicar o instalador e o versao.json é um passo manual da Klivfy.
  Precisa do Windows, do SDK do .NET 10, do signtool (Windows SDK) e do PowerShell 7. A chave privada nunca sai do repositório de certificados.
.EXAMPLE
  pwsh scripts/release/gerar-release.ps1 -Versao 1.2.0 -Impressao 0123ABCD...
#>
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Versao,
    [Parameter(Mandatory)][string]$Impressao,         # impressão digital (SHA-1) do certificado no repositório do Windows
    [string]$CarimboDeTempo = 'http://timestamp.digicert.com',
    [string]$Saida = (Join-Path $PSScriptRoot "..\..\publish\release\$Versao"),
    [string]$Notas = ''
)

$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Use o PowerShell 7 (pwsh).' }
$raiz = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$signtool = (Get-Command signtool.exe -ErrorAction SilentlyContinue)?.Source
if (-not $signtool) { throw 'signtool.exe não encontrado (instale o Windows SDK e abra o Prompt do Desenvolvedor).' }
New-Item -ItemType Directory -Force -Path $Saida | Out-Null

foreach ($rid in 'x64', 'arm64') {
    dotnet publish "$raiz\src\NotebookDoctor\NotebookDoctor.csproj" -c Release -r "win-$rid" --self-contained true `
        -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:Version=$Versao -o "$Saida\$rid"
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish ($rid) falhou." }
}

$setup = Join-Path $Saida "NotebookDoctor-Setup-$Versao.exe"

# O instalador carrega os executáveis, então eles são assinados antes de entrar nele; o instalador é assinado depois
function Assinar([string]$f) {
    & $signtool sign /sha1 $Impressao /fd SHA256 /tr $CarimboDeTempo /td SHA256 /d 'Notebook Doctor' $f
    if ($LASTEXITCODE -ne 0) { throw "Assinatura falhou: $f" }
    & $signtool verify /pa /v $f
    if ($LASTEXITCODE -ne 0) { throw "A assinatura não passou na conferência: $f" }
}
Assinar "$Saida\x64\NotebookDoctor.exe"
Assinar "$Saida\arm64\NotebookDoctor.exe"
& "$PSScriptRoot\construir-instalador.ps1" -Versao $Versao -OrigemX64 "$Saida\x64" -OrigemArm64 "$Saida\arm64" -Saida $Saida | Out-Null
Assinar $setup

$versaoDoArquivo = (Get-Item -LiteralPath $setup).VersionInfo.FileVersion.Trim()
if ([version]$versaoDoArquivo -ne [version]$Versao -and $versaoDoArquivo -ne "$Versao.0") { throw "O instalador diz ser a versão $versaoDoArquivo, e não a $Versao." }

# Quem assinou precisa ser quem o app aceita; senão toda atualização seria recusada no computador das pessoas
$fonte = Get-Content -Raw -LiteralPath "$raiz\src\NotebookDoctor.Core\PublisherSignature.cs"
$cert = (Get-AuthenticodeSignature -LiteralPath $setup).SignerCertificate
$nomes = [regex]::Matches([regex]::Match($fonte, 'Organizations\s*=\s*\[([^\]]*)\]').Groups[1].Value, '"([^"]+)"') | ForEach-Object { $_.Groups[1].Value }
if (-not $nomes) { throw 'Não encontrei os nomes aceitos em PublisherSignature.Organizations.' }
$partes = $cert.SubjectName.EnumerateRelativeDistinguishedNames() | ForEach-Object { [pscustomobject]@{ Tipo = $_.GetSingleElementType().Value; Valor = $_.GetSingleElementValue() } }
foreach ($campo in @{ Nome = 'organização (O)'; Oid = '2.5.4.10' }, @{ Nome = 'nome comum (CN)'; Oid = '2.5.4.3' }) {
    $valores = @($partes | Where-Object Tipo -EQ $campo.Oid | ForEach-Object Valor)
    if ($valores.Count -ne 1 -or $nomes -cnotcontains $valores[0]) { throw "O certificado tem $($campo.Nome) '$($valores -join "', '")', e o app só aceita: $($nomes -join ', ')." }
}
$finalidades = $cert.Extensions | Where-Object { $_ -is [System.Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension] } | ForEach-Object { $_.EnhancedKeyUsages } | ForEach-Object Value
if (@($finalidades) -notcontains '1.3.6.1.5.5.7.3.3') { throw 'O certificado não tem a finalidade de assinatura de código.' }

# A chave de quem assinou precisa ser uma das fixadas no código
$fixadas = [regex]::Matches(($fonte -replace '(?s)^.*PinnedKeys\s*=', ''), '"([0-9A-Fa-f]{64})"') | ForEach-Object { $_.Groups[1].Value.ToUpperInvariant() }
$chave = [Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData($cert.PublicKey.ExportSubjectPublicKeyInfo()))
if ($fixadas.Count -eq 0) { Write-Warning "PublisherSignature.PinnedKeys está vazia. Preencha com: $chave" }
elseif ($fixadas -notcontains $chave) { throw "A chave do certificado ($chave) não está em PinnedKeys: o app recusaria esta atualização." }

$sha = (Get-FileHash -Algorithm SHA256 -LiteralPath $setup).Hash
$manifesto = [ordered]@{
    version = $Versao
    url     = "https://klivfy.com/notebookdoctor/downloads/NotebookDoctor-Setup-$Versao.exe"
    sha256  = $sha
    notes   = $Notas
}
$json = $manifesto | ConvertTo-Json
[System.IO.File]::WriteAllText("$Saida\versao.json", $json, [System.Text.UTF8Encoding]::new($false))

"Pronto em $Saida"
"SHA-256 do instalador: $sha"
"Publique o instalador em ...\downloads\ e o versao.json em https://klivfy.com/notebookdoctor/versao.json"
