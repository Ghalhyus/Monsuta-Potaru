# Envoie les musiques du site (tous les .mp3 de MonsutaPotaru/wwwroot/images/sons/ : animation d'échange) dans le
# dossier des images du serveur, ~/monsuta-potaru-images/sons. Aucune pour l'instant : les pistes de HeartGold /
# SoulSilver ont été retirées avant la bêta (musique protégée) ; n'envoyer que des musiques libres (CC0, CC BY…),
# citées dans les « Crédits » du README. Elles ne sont pas dans Git. À lancer une fois, et quand un fichier change ; le site les joue aussitôt, sans
# redémarrage (un fichier absent : rien n'est joué).
#   deploy\sons-serveur.cmd debian@IP_DU_VPS
param(
    [Parameter(Mandatory = $true)] [string] $Serveur
)
$ErrorActionPreference = "Stop"
$dossier = Join-Path $PSScriptRoot "..\MonsutaPotaru\wwwroot\images\sons"
$sons = @(Get-ChildItem -Path $dossier -Filter *.mp3 -ErrorAction SilentlyContinue)
if ($sons.Count -eq 0) {
    throw "Musiques absentes : $dossier. Y déposer des musiques libres nommées echange.mp3, evolution.mp3 et felicitations.mp3."
}

Write-Host "== Envoi des $($sons.Count) musiques vers $Serveur"
ssh $Serveur "mkdir -p ~/monsuta-potaru-images/sons"
if ($LASTEXITCODE -ne 0) { throw "Connexion impossible (adresse, utilisateur ou connexion SSH ?)." }
scp $sons.FullName "${Serveur}:monsuta-potaru-images/sons/"
if ($LASTEXITCODE -ne 0) { throw "Envoi impossible (voir les messages ci-dessus)." }
Write-Host "Musiques envoyées."
