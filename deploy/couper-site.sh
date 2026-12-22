#!/usr/bin/env bash
# Fuite de données (ou doute sérieux) : coupe le site et met les traces à l'abri. Procédure complète : Google Doc privé
# « Fuite de données » (docs/claude/securite.md). À lancer sur le VPS, sans sudo :
#   bash ~/monsuta-potaru/deploy/couper-site.sh             coupe et garde les traces
#   bash ~/monsuta-potaru/deploy/couper-site.sh --adresses  adresses mail des joueurs, pour les prévenir
#   bash ~/monsuta-potaru/deploy/couper-site.sh --rouvrir   rouvre le site, sans changer de version
# Tant que le fichier .site-coupe existe, la copie de nuit (sauvegarder.sh) et les mises en ligne (cd.yml, publier.ps1)
# ne font rien : elles relanceraient le site, et une mise en ligne efface le journal de l'ancien conteneur. Le journal des
# visites (6 mois) n'est purgé que par Caddy lui-même : arrêté, il n'efface plus rien.
set -uo pipefail # pas de -e : une trace qui manque ne doit pas empêcher les autres
umask 077
cd "$(dirname "$0")/.." || exit 1

MARQUE=.site-coupe
VOLUME=monsuta-potaru_monsuta-potaru-data
VOLUME_JOURNAL=monsuta-potaru_caddy-journal
INCIDENTS="$HOME/incidents"
manques=0

# Copie un volume entier dans une archive des traces.
archiver() {
    docker run --rm -v "$1":/data:ro -v "$dossier":/backup alpine tar czf "/backup/$2" -C /data .
}

# Garde la sortie d'une commande dans un fichier de traces ; un échec est signalé, sans arrêter le script.
garder() {
    local fichier="$1"
    shift
    if "$@" > "$dossier/$fichier" 2>&1; then
        echo "  ok : $fichier"
    else
        echo "  MANQUE : $fichier (« $* » a échoué, voir ce fichier)"
        manques=$((manques + 1))
    fi
}

en_marche() {
    docker compose ps --status running --quiet
}

couper() {
    local dossier
    dossier="$INCIDENTS/$(date +%F-%H%M%S)"
    mkdir -p "$dossier" || exit 1
    date '+Coupé le %F à %T' | tee "$MARQUE"

    echo "== 1/4 Ce qui disparaît avec la coupure"
    garder conteneurs.txt docker compose ps --all
    garder connexions.txt ss -tn
    garder sessions.txt who

    echo "== 2/4 Coupure"
    docker compose stop caddy monsuta-potaru
    local reste
    if ! reste=$(en_marche) || [[ -n "$reste" ]]; then
        echo "ATTENTION : LE SITE N'EST PAS COUPÉ. Arrête le VPS depuis l'espace client d'OVH."
        manques=$((manques + 1))
    fi

    echo "== 3/4 Traces, dans $dossier"
    garder journal-visites.log archiver "$VOLUME_JOURNAL" journal-visites.tgz
    garder journal-caddy.txt docker compose logs --no-color --timestamps caddy
    garder journal-site.txt docker compose logs --no-color --timestamps monsuta-potaru
    garder journal-ssh.txt sudo journalctl -u ssh --no-pager -o short-iso
    garder connexions-serveur.txt last -F
    garder cles-ssh.txt cat "$HOME/.ssh/authorized_keys"
    garder taches-cron.txt crontab -l
    garder donnees.log archiver "$VOLUME" donnees.tgz
    # Liens et non copies (même disque, pas de place en plus) : la purge des 14 jours n'efface plus ces archives.
    if compgen -G "$HOME/sauvegardes/*.tgz" > /dev/null; then
        mkdir -p "$dossier/copies-de-nuit"
        garder copies-de-nuit.log cp -l "$HOME"/sauvegardes/*.tgz "$dossier/copies-de-nuit/"
    fi

    echo "== 4/4 Empreintes (pour prouver que les traces n'ont pas changé)"
    (cd "$dossier" && find . -type f ! -name empreintes.txt -exec sha256sum {} + > empreintes.txt)

    echo
    [[ "$manques" -eq 0 ]] && echo "Site coupé, traces gardées dans $dossier." ||
        echo "Terminé avec $manques problème(s) : relis les lignes MANQUE et ATTENTION ci-dessus."
    echo "Note l'heure dans le registre des incidents. Suite : la procédure « Fuite de données »."
    [[ "$manques" -eq 0 ]]
}

rouvrir() {
    rm -f "$MARQUE"
    docker compose start monsuta-potaru caddy && echo "Site rouvert, avec la même version qu'avant la coupure."
}

# Lues dans la dernière copie des données, site coupé ou non. Séparées par des virgules, à coller en copie cachée (Cci).
adresses() {
    local derniere temporaire
    derniere=$(find "$INCIDENTS" -mindepth 2 -maxdepth 2 -name donnees.tgz 2> /dev/null | sort | tail -n 1)
    if [[ -z "$derniere" ]]; then
        echo "Aucune copie des données dans $INCIDENTS : lance d'abord ce script sans option." >&2
        exit 1
    fi
    temporaire=$(mktemp -d)
    # shellcheck disable=SC2064 # la valeur d'aujourd'hui, voulue
    trap "rm -rf '$temporaire'" EXIT
    tar -xzf "$derniere" -C "$temporaire" --wildcards './app.db*' || exit 1
    python3 - "$temporaire/app.db" <<'PYTHON'
import sqlite3
import sys

base = sqlite3.connect(sys.argv[1])
print(", ".join(ligne[0] for ligne in base.execute(
    "SELECT Email FROM AspNetUsers WHERE Email IS NOT NULL AND Email <> '' ORDER BY Email")))
base.close()
PYTHON
}

if [[ "$(id -u)" -eq 0 ]]; then
    echo "À lancer sans sudo, avec l'utilisateur du site (le script demande sudo lui-même)."
    exit 1
fi
case "${1:-}" in
    "") couper ;;
    --rouvrir) rouvrir ;;
    --adresses) adresses ;;
    *)
        echo "Option inconnue : $1 (attendu : rien, --rouvrir ou --adresses)."
        exit 1
        ;;
esac
