<#
.SYNOPSIS
  Cria um certificado de assinatura de código de DESENVOLVIMENTO (autoassinado) CN=O=Klivfy.
.DESCRIPTION
  Serve só para exercitar chave-publica.ps1 / gerar-release.ps1 nesta máquina.
  NÃO publique PinnedKeys deste certificado nem distribua instaladores assinados com ele —
  o Windows e o SmartScreen não confiam nele. Para produção, compre um certificado Authenticode
  em nome da Klivfy e use chave-publica.ps1 no .cer oficial.
#>
param(
    [string]$Saida = (Join-Path (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path 'artifacts/certs'),
    [string]$NomeArquivo = 'klivfy-dev-codesign'
)

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $Saida | Out-Null

$cerPath = Join-Path $Saida "$NomeArquivo.cer"
$pfxPath = Join-Path $Saida "$NomeArquivo.pfx"
$pwdFile = Join-Path $Saida "$NomeArquivo.pwd.txt"

if (Test-Path $pfxPath) {
    Write-Host "Já existe: $pfxPath"
} else {
    $plain = -join ((48..57 + 65..90 + 97..122 | Get-Random -Count 24 | ForEach-Object { [char]$_ }))
    $secure = ConvertTo-SecureString -String $plain -Force -AsPlainText
    $cert = New-SelfSignedCertificate `
        -Type CodeSigningCert `
        -Subject 'CN=Klivfy, O=Klivfy' `
        -KeyExportPolicy Exportable `
        -KeySpec Signature `
        -KeyLength 2048 `
        -HashAlgorithm SHA256 `
        -NotAfter (Get-Date).AddYears(2) `
        -CertStoreLocation 'Cert:\CurrentUser\My'
    Export-Certificate -Cert $cert -FilePath $cerPath | Out-Null
    Export-PfxCertificate -Cert $cert -FilePath $pfxPath -Password $secure | Out-Null
    Set-Content -Path $pwdFile -Value $plain -Encoding ascii
    Write-Host "Criado certificado DEV em Cert:\CurrentUser\My ($($cert.Thumbprint))"
}

Write-Host "CER: $cerPath"
Write-Host "PFX: $pfxPath"
Write-Host "Rode: pwsh scripts/release/chave-publica.ps1 -Arquivo `"$cerPath`""
Write-Host "NÃO faça commit do .pfx nem da senha. artifacts/certs/ deve ficar fora do git."
