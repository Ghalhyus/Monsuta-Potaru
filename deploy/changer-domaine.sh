#!/usr/bin/env bash
# Change l'adresse du site : à lancer sur le VPS, une fois le DNS changé (type A vers l'IP du VPS), avec tous les noms qui
# doivent afficher le site, le principal d'abord :
#   bash ~/monsuta-potaru/deploy/changer-domaine.sh monsuta-potaru.fr www.monsuta-potaru.fr
# L'ancienne adresse ne répond plus ensuite (pas de redirection : choix du 2026-12-21). Si un des noms ne répond pas en
# HTTPS au bout de 3 minutes, l'ancienne adresse est remise. Pour revenir en arrière plus tard : relancer avec les anciens
# noms. Caddy et le site redémarrent (quelques secondes de coupure) : le site met son adresse dans les liens de ses mails.
set -uo pipefail
cd "$(dirname "$0")/.." || exit 1

arreter() {
    echo "ARRÊT : $1 Rien n'a été changé."
    exit 1
}

# Recrée les conteneurs dont un réglage a changé : les deux lisent DOMAIN.
redemarrer() {
    docker compose up -d --no-deps monsuta-potaru caddy < /dev/null
}

# Page d'accueil reçue avec un certificat valide, par ce serveur (--resolve : sans dépendre du cache DNS).
repond() {
    [[ "$(curl -s -o /dev/null -m 10 -w '%{http_code}' --resolve "$1:443:127.0.0.1" "https://$1/")" == 200 ]]
}

tous_repondent() {
    local nom
    for nom in "$@"; do
        repond "$nom" || return 1
    done
}

[[ $# -gt 0 ]] || arreter "donne le nom de domaine, par exemple : monsuta-potaru.fr www.monsuta-potaru.fr."
[[ ! -f .site-coupe ]] || arreter "le site est coupé (couper-site.sh)."
[[ "$(grep -c '^DOMAIN=' .env)" == 1 ]] || arreter "il faut une seule ligne DOMAIN dans .env."

ip=$(ip -4 route get 1.1.1.1 | sed -nE 's/.* src ([0-9.]+).*/\1/p')
for nom in "$@"; do
    [[ "$nom" =~ ^([a-z0-9]([a-z0-9-]*[a-z0-9])?\.)+[a-z]{2,}$ ]] || arreter "« $nom » n'est pas un nom de domaine."
    # Un certificat demandé avant le DNS échoue, et Let's Encrypt limite le nombre d'échecs.
    adresses=$(getent ahostsv4 "$nom" | awk '{print $1}' | sort -u)
    [[ "$adresses" == "$ip" ]] || arreter "$nom pointe vers « ${adresses:-rien} » et non vers ce serveur ($ip)."
done

ancien=$(grep '^DOMAIN=' .env | cut -d= -f2-)
nouveau=$(printf '%s, ' "$@")
nouveau=${nouveau%, }
[[ "$nouveau" != "$ancien" ]] || arreter "le site a déjà cette adresse."

echo "Adresse : $ancien -> $nouveau"
sed -i "s/^DOMAIN=.*/DOMAIN=$nouveau/" .env
redemarrer
for _ in $(seq "${ESSAIS:-36}"); do
    if tous_repondent "$@"; then
        echo "Le site répond en HTTPS : https://$1"
        exit 0
    fi
    sleep "${PAUSE:-5}"
done

echo "ÉCHEC : pas de réponse en HTTPS. Retour à l'ancienne adresse ($ancien)."
docker compose logs --no-color --tail 200 caddy < /dev/null | grep -E '"level":"(error|warn)"' | tail -n 5 | cut -c1-500
sed -i "s/^DOMAIN=.*/DOMAIN=$ancien/" .env
redemarrer
exit 1
