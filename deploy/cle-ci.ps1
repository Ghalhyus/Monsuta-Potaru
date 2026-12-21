# Crée la clé SSH de la CI (secret VPS_IMAGES_SSH_KEY de GitHub), qui ne sait faire qu'une chose : lire les images du
# serveur. ci.yml tourne à chaque push, sur toutes les branches : il ne doit pas avoir la clé du déploiement, gardée dans
# les secrets de l'environnement « production » (approbation). Relancer remplace la clé (l'ancienne ne marche plus).
#   deploy\cle-ci.cmd debian@IP_DU_VPS
# La clé privée n'est ni affichée ni gardée sur le PC : elle passe par le presse-papiers, vidé à la fin.
param(
    [Parameter(Mandatory = $true)] [string] $Serveur
)
$ErrorActionPreference = "Stop"
$nom = "github-ci-images"
$temp = Join-Path $env:TEMP ([IO.Path]::GetRandomFileName())
New-Item -ItemType Directory $temp | Out-Null
try {
    Write-Host "== 1/3 Nouvelle clé, autorisée sur $Serveur pour lire les images seulement"
    $cle = Join-Path $temp $nom
    ssh-keygen -q -t ed25519 -N '""' -C $nom -f $cle
    if ($LASTEXITCODE -ne 0) { throw "La clé n'a pas pu être créée." }
    $publique = (Get-Content "$cle.pub" -Raw).Trim()

    # « command= » : le serveur lance toujours cette commande, quoi que demande la machine de GitHub.
    # Une clé de CI déjà présente est remplacée ; les autres lignes ne bougent pas (copie gardée à côté).
    $script = @'
set -euo pipefail
umask 077
cles="$HOME/.ssh/authorized_keys"
cp -p "$cles" "$cles.avant-cle-ci"
nouveau=$(mktemp)
grep -v ' NOM$' "$cles" > "$nouveau" || true
echo 'restrict,command="tar -czf - -C ~/monsuta-potaru-images ." PUBLIQUE' >> "$nouveau"
cat "$nouveau" > "$cles"
rm -f "$nouveau"
'@
    $script = $script.Replace("`r", "").Replace("NOM", $nom).Replace("PUBLIQUE", $publique) + "`n"
    # En base64 : PowerShell 5.1 abîme les guillemets passés à un programme.
    $code = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($script))
    ssh $Serveur "echo $code | base64 -d | bash"
    if ($LASTEXITCODE -ne 0) { throw "La clé n'a pas pu être ajoutée sur le serveur (voir le message ci-dessus)." }

    Write-Host "== 2/3 Essai : une autre commande est demandée, seules les images doivent arriver"
    $archive = Join-Path $temp "images.tgz"
    $options = "-i `"$cle`" -o IdentitiesOnly=yes -o BatchMode=yes $Serveur `"echo cle-non-bridee`""
    $essai = Start-Process ssh -ArgumentList $options -RedirectStandardOutput $archive -NoNewWindow -Wait -PassThru
    if ($essai.ExitCode -ne 0) { throw "La nouvelle clé est refusée par le serveur." }
    $images = @(& "$env:SystemRoot\System32\tar.exe" -tzf $archive | Where-Object { $_ -notmatch '/$' }).Count
    if ($LASTEXITCODE -ne 0 -or $images -eq 0) { throw "Le serveur n'a pas renvoyé les images : la clé n'est pas bridée comme prévu." }
    Write-Host "   $images images reçues : la clé marche, et ne fait rien d'autre."

    Write-Host "== 3/3 Secret de GitHub"
    Set-Clipboard -Value ((Get-Content $cle -Raw).Replace("`r", ""))
    Write-Host "   La clé privée est dans le presse-papiers. Colle-la dans GitHub :"
    Write-Host "   Settings > Secrets and variables > Actions > New repository secret, nom : VPS_IMAGES_SSH_KEY"
    Read-Host "   Appuie sur Entrée une fois le secret enregistré (le presse-papiers sera vidé)" | Out-Null
    Set-Clipboard -Value " "
    Write-Host "Terminé. Si l'historique du presse-papiers de Windows est activé (Win + V), efface aussi la clé de cette liste."
}
finally {
    Remove-Item $temp -Recurse -Force
}
