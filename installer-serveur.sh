#!/usr/bin/env bash
# Installe le serveur de la réunion sur un serveur Ubuntu neuf (Oracle Cloud, Hetzner…), en une seule commande.
#
#   bash installer-serveur.sh moussidalethiernosamba.com ReunionMensuelle-v6.2.0.zip
#
# 1. installe Docker et les outils nécessaires ;
# 2. ouvre les ports 80 et 443 dans le pare-feu du serveur ;
# 3. décompresse le logiciel dans ~/ReunionMensuelle ;
# 4. crée le fichier .env (adresse du site et code d'installation tiré au hasard) ;
# 5. vérifie que l'adresse pointe bien vers ce serveur ;
# 6. construit et démarre le site, avec le certificat HTTPS automatique ;
# 7. affiche le code d'installation à saisir pour créer le compte du président.
set -euo pipefail

DOMAINE="${1:-}"
ZIP="${2:-}"
DOSSIER="$HOME/ReunionMensuelle"

erreur() { echo; echo "ERREUR : $*" >&2; exit 1; }
etape() { echo; echo "==> $*"; }

[ -n "$DOMAINE" ] && [ -n "$ZIP" ] || erreur "utilisation : bash installer-serveur.sh moussidalethiernosamba.com ReunionMensuelle-v6.2.0.zip"
[ -f "$ZIP" ] || erreur "le fichier $ZIP est introuvable. Envoyez-le d'abord sur le serveur (commande scp du guide)."
[[ "$DOMAINE" =~ ^[a-z0-9.-]+\.[a-z]{2,}$ ]] || erreur "l'adresse « $DOMAINE » n'est pas valide (lettres minuscules, sans https://)."
[ "$(id -u)" -ne 0 ] || erreur "lancez ce script avec votre utilisateur habituel (ubuntu), pas avec sudo."
ZIP="$(cd "$(dirname "$ZIP")" && pwd)/$(basename "$ZIP")"

etape "1/7  Installation de Docker et des outils (quelques minutes)…"
sudo apt-get -o DPkg::Lock::Timeout=600 update -qq
sudo DEBIAN_FRONTEND=noninteractive apt-get -o DPkg::Lock::Timeout=600 install -y -qq unzip curl openssl dnsutils iptables-persistent >/dev/null
if ! command -v docker >/dev/null; then
  curl -fsSL https://get.docker.com | sudo sh >/dev/null
fi
sudo usermod -aG docker "$USER"
DOCKER="sudo docker"

# Petit serveur (1 Go de mémoire) : un fichier d'échange de 2 Go évite que la construction s'arrête faute de mémoire.
if [ "$(awk '/MemTotal/{print int($2/1024)}' /proc/meminfo)" -lt 1800 ] && ! swapon --show | grep -q .; then
  sudo fallocate -l 2G /swapfile && sudo chmod 600 /swapfile && sudo mkswap /swapfile >/dev/null && sudo swapon /swapfile
  echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab >/dev/null
fi

etape "2/7  Ouverture des ports 80 et 443…"
# Les images Ubuntu d'Oracle bloquent tout sauf SSH : on ajoute les deux ports avant la règle de rejet.
REJET="$(sudo iptables -L INPUT --line-numbers -n | awk '$2=="REJECT"{print $1; exit}')"
for port in 443 80; do
  if [ -n "$REJET" ] && ! sudo iptables -C INPUT -p tcp --dport "$port" -m state --state NEW -j ACCEPT 2>/dev/null; then
    sudo iptables -I INPUT "$REJET" -p tcp --dport "$port" -m state --state NEW -j ACCEPT
  fi
done
sudo netfilter-persistent save >/dev/null 2>&1 || true

etape "3/7  Décompression du logiciel dans $DOSSIER…"
if [ -f "$DOSSIER/.env" ]; then
  erreur "le serveur est déjà installé dans $DOSSIER. Pour une nouvelle version, utilisez : cd $DOSSIER && ./mettre-a-jour.sh $ZIP"
fi
TEMP="$(mktemp -d)"; trap 'rm -rf "$TEMP"' EXIT
unzip -q "$ZIP" -d "$TEMP"
# Le zip livré (dossier ReunionMensuelle) comme celui de GitHub (dossier reunion-mensuelle-main) conviennent.
SOURCE="$(dirname "$(find "$TEMP" -maxdepth 2 -name docker-compose.yml | head -n1)")"
[ -f "$SOURCE/docker-compose.yml" ] || erreur "ce zip ne contient pas le serveur (docker-compose.yml introuvable)."
mkdir -p "$DOSSIER"
cp -a "$SOURCE"/. "$DOSSIER"/
chmod +x "$DOSSIER/mettre-a-jour.sh"
cd "$DOSSIER"

etape "4/7  Création du fichier .env…"
CODE="${CODE_INSTALLATION:-$(openssl rand -hex 8 | tr 'a-f' 'A-F')}"
cp exemple.env .env
sed -i "s|^DOMAINE=.*|DOMAINE=$DOMAINE|; s|^CODE_INSTALLATION=.*|CODE_INSTALLATION=$CODE|" .env
chmod 600 .env

etape "5/7  Vérification de l'adresse $DOMAINE…"
IP_SERVEUR="$(curl -fsS4 --max-time 10 https://api.ipify.org || true)"
IP_DNS="$(dig +short A "$DOMAINE" @1.1.1.1 | tail -n1)"
echo "     Adresse IP de ce serveur : ${IP_SERVEUR:-inconnue}"
echo "     $DOMAINE pointe vers     : ${IP_DNS:-rien pour le moment}"
if [ -z "$IP_DNS" ] || [ "$IP_DNS" != "$IP_SERVEUR" ]; then
  echo
  echo "     ATTENTION : $DOMAINE ne pointe pas encore vers ce serveur."
  echo "     Chez le vendeur du nom, créez un enregistrement A : nom « @ », valeur $IP_SERVEUR."
  echo "     Le site démarre quand même ; le certificat HTTPS arrivera tout seul dès que l'adresse pointera ici."
fi

etape "6/7  Construction et démarrage du site (5 à 10 minutes la première fois)…"
$DOCKER compose up -d --build

etape "7/7  Attente du site…"
for i in $(seq 1 60); do
  if curl -fsS --max-time 5 "https://$DOMAINE/etat" >/dev/null 2>&1; then
    echo "     Le site répond en HTTPS : https://$DOMAINE"
    break
  fi
  [ "$i" -eq 60 ] && echo "     Le site ne répond pas encore en HTTPS (adresse pas encore propagée ?). Réessayez dans quelques minutes : https://$DOMAINE"
  sleep 5
done

cat <<FIN

------------------------------------------------------------------
 Installation terminée.

 1. Ouvrez https://$DOMAINE
 2. Saisissez le code d'installation :   $CODE
 3. Créez le compte du président (nom, identifiant, mot de passe).

 Le code est aussi gardé dans $DOSSIER/.env.
 Voir ce qui se passe :   cd $DOSSIER && sudo docker compose logs --tail 50 reunion
 Mettre à jour plus tard : cd $DOSSIER && ./mettre-a-jour.sh ~/ReunionMensuelle-vX.zip
------------------------------------------------------------------
FIN
