# Envoie Monsuta Potaru sur le VPS puis le (re)construit et le redémarre. À lancer depuis Windows :
#   deploy\publier.cmd ubuntu@IP_DU_VPS   (lanceur qui contourne le blocage des scripts PowerShell)
# Première fois : le script s'arrête après l'envoi et indique la commande d'installation à lancer sur le VPS.
# Les données (base, sauvegardes) ne sont jamais touchées : elles sont dans un volume Docker sur le serveur.
param(
    [Parameter(Mandatory = $true)] [string] $Serveur,
    [string] $Dossier = "monsuta-potaru"
)
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")

$archive = Join-Path $env:TEMP "monsuta-potaru.tgz"
Write-Host "== Préparation de l'archive"
# Sans les images : elles sont dans ~/monsuta-potaru-images sur le serveur (deploy\images-serveur.cmd). Avec outils/, pour
# que le script des images soit sur le serveur.
tar -czf $archive --exclude=bin --exclude=obj --exclude=.vs --exclude="app.db*" --exclude="*.db" --exclude="*.db-*" --exclude=backups --exclude=keys --exclude=node_modules `
    --exclude=MonsutaPotaru/wwwroot/images Dockerfile .dockerignore docker-compose.yml Caddyfile .env.example MonsutaPotaru.sln MonsutaPotaru deploy outils showdown
if ($LASTEXITCODE -ne 0) { throw "Impossible de créer l'archive." }

Write-Host "== Envoi vers $Serveur"
scp $archive "${Serveur}:monsuta-potaru.tgz"
if ($LASTEXITCODE -ne 0) { throw "Envoi impossible (adresse, utilisateur ou connexion SSH ?)." }

Write-Host "== Mise à jour sur le serveur"
# Après la reconstruction : Caddy redémarré si le Caddyfile a changé (monté seul, le conteneur ne voit pas le fichier
# réécrit par tar), anciennes images et cache de construction de plus de 3 jours retirés (comme cd.yml).
# Dossier des images créé avant Docker : sinon Docker le crée au nom de root et le script des images ne peut plus y écrire.
# Dossiers de code vidés avant d'extraire : tar écrit par-dessus sans retirer les fichiers supprimés du dépôt, que Docker
# compilerait encore (comme cd.yml). Les données sont dans le volume Docker, les images à part, le .env à la racine.
# Images de base (.NET, Node.js) retéléchargées si elles ont changé (--pull) : correctifs de sécurité (comme cd.yml).
# Site coupé après une fuite de données (couper-site.sh) : rien n'est changé (comme cd.yml).
$commande = "if [ -f $Dossier/.site-coupe ]; then echo 'Site coupé par couper-site.sh, rien de changé. Pour mettre en ligne quand même : retirer $Dossier/.site-coupe sur le VPS.'; exit 1; fi; " +
    "mkdir -p $Dossier ~/monsuta-potaru-images && (cd $Dossier && rm -rf MonsutaPotaru deploy outils showdown) && tar -xzf monsuta-potaru.tgz -C $Dossier && cd $Dossier && " +
    "if [ -f .env ]; then docker compose build --pull && docker compose up -d && " +
    "{ docker compose exec -T caddy cat /etc/caddy/Caddyfile | cmp -s - Caddyfile || docker compose restart caddy; } && " +
    "docker image prune -f > /dev/null && docker builder prune -f --filter until=72h > /dev/null && echo 'Monsuta Potaru est à jour.'; " +
    "else echo 'Première installation : connecte-toi au VPS et lance  bash ~/$Dossier/deploy/installer-serveur.sh'; fi"
ssh $Serveur $commande
if ($LASTEXITCODE -ne 0) { throw "La mise à jour sur le serveur a échoué (voir les messages ci-dessus)." }
