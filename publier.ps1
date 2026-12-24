# Prépare le logiciel à installer sur les ordinateurs (Windows 64 bits, .NET inclus).
# Exemple : .\publier.ps1 -Serveur https://reunion.exemple.com
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^https://')]
    [string]$Serveur
)
$ErrorActionPreference = 'Stop'
$dossier = Join-Path $PSScriptRoot 'publication\ReunionMensuelle'
if (Test-Path $dossier) { Remove-Item $dossier -Recurse -Force }

dotnet publish "$PSScriptRoot\ReunionMensuelle" -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o $dossier
if ($LASTEXITCODE -ne 0) { throw 'La publication a échoué.' }

# Le logiciel lit cette adresse au premier lancement : personne n'a à la taper.
Set-Content -Path (Join-Path $dossier 'serveur.txt') -Value $Serveur -Encoding ascii
Compress-Archive -Path $dossier -DestinationPath "$dossier.zip" -Force
Write-Host "Fichier à envoyer : $dossier.zip"
