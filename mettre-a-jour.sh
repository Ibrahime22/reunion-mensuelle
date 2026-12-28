#!/usr/bin/env bash
# Met le serveur à jour en une seule commande, sans perdre les données.
#
#   cd ~/ReunionMensuelle
#   ./mettre-a-jour.sh ~/ReunionMensuelle-v6.3.0.zip
#
# Le zip peut aussi être celui de GitHub (bouton « Code › Download ZIP », ou
#   curl -fsSL -o ~/reunion.zip https://github.com/Ibrahime22/reunion-mensuelle/archive/refs/heads/main.zip).
#
# 1. sauvegarde la base (copie gardée dans sauvegardes-maj/ sur le serveur) ;
# 2. garde l'ancienne version du logiciel (ancienne-version.tar.gz) ;
# 3. remplace le logiciel par celui du zip, sans toucher au fichier .env ;
# 4. reconstruit et redémarre ;
# 5. vérifie que le site répond. Sinon, remet l'ancienne version toute seule.
set -euo pipefail

ZIP="${1:-}"
DOSSIER="$(cd "$(dirname "$0")" && pwd)"
cd "$DOSSIER"

erreur() { echo "ERREUR : $*" >&2; exit 1; }
[ -n "$ZIP" ] || erreur "indiquez le fichier zip de la nouvelle version, par exemple : ./mettre-a-jour.sh ~/ReunionMensuelle-v6.0.0.zip"
[ -f "$ZIP" ] || erreur "le fichier $ZIP n'existe pas."
[ -f .env ] || erreur "lancez ce script dans le dossier du serveur (celui qui contient le fichier .env)."
command -v unzip >/dev/null || erreur "installez unzip : sudo apt install -y unzip"
DOMAINE="$(grep -E '^DOMAINE=' .env | cut -d= -f2- | tr -d '"' | tr -d "'")"
[ -n "$DOMAINE" ] || erreur "DOMAINE est vide dans le fichier .env."

# Docker demande « sudo » si le compte n'est pas dans le groupe docker.
docker() { if command docker info >/dev/null 2>&1; then command docker "$@"; else sudo docker "$@"; fi; }

QUAND="$(date +%Y-%m-%d-%H%M)"
mkdir -p sauvegardes-maj

echo "1/5  Sauvegarde de la base…"
docker compose exec -T reunion dotnet ReunionMensuelle.Serveur.dll sauvegarder "/donnees/avant-maj-$QUAND.db"
docker compose cp "reunion:/donnees/avant-maj-$QUAND.db" "sauvegardes-maj/avant-maj-$QUAND.db"
echo "     Copie gardée : $DOSSIER/sauvegardes-maj/avant-maj-$QUAND.db"

echo "2/5  Mise de côté de la version actuelle…"
# L'archive est écrite hors du dossier, sinon tar voit le dossier changer pendant la copie.
ARCHIVE="$(mktemp /tmp/ancienne-version.XXXXXX.tar.gz)"
tar --exclude=./sauvegardes-maj --exclude=./ancienne-version.tar.gz -czf "$ARCHIVE" . || [ $? -eq 1 ]
mv -f "$ARCHIVE" ancienne-version.tar.gz

echo "3/5  Installation de la nouvelle version…"
TEMP="$(mktemp -d)"
trap 'rm -rf "$TEMP"' EXIT
unzip -q "$ZIP" -d "$TEMP"
# Le logiciel est à la racine du zip, ou dans un dossier (ReunionMensuelle/, reunion-mensuelle-main/ pour GitHub).
COMPOSE="$(find "$TEMP" -maxdepth 3 -name docker-compose.yml -print | head -n 1)"
[ -n "$COMPOSE" ] || erreur "ce zip ne contient pas le serveur (docker-compose.yml introuvable). Rien n'a été changé."
SOURCE="$(dirname "$COMPOSE")"
for element in "$SOURCE"/* "$SOURCE"/.dockerignore; do
  [ -e "$element" ] || continue
  nom="$(basename "$element")"
  [ "$nom" = ".env" ] && continue
  rm -rf "./$nom"
  cp -a "$element" "./$nom"
done
chmod +x mettre-a-jour.sh regler-copie.sh 2>/dev/null || true

echo "4/5  Reconstruction et redémarrage (quelques minutes)…"
docker compose up -d --build

echo "5/5  Vérification…"
for i in $(seq 1 40); do
  if curl -fsS --max-time 5 "https://$DOMAINE/etat" >/dev/null 2>&1; then
    echo "     $(curl -fsS --max-time 5 "https://$DOMAINE/etat")"
    echo "Mise à jour terminée. Ouvrez https://$DOMAINE et rechargez la page."
    exit 0
  fi
  sleep 3
done

echo "Le site ne répond pas : retour à l'ancienne version…" >&2
find . -mindepth 1 -maxdepth 1 ! -name .env ! -name sauvegardes-maj ! -name ancienne-version.tar.gz -exec rm -rf {} +
tar -xzf ancienne-version.tar.gz
docker compose up -d --build
echo "L'ancienne version est remise. Les données n'ont pas été touchées ; une copie est dans sauvegardes-maj/." >&2
echo "Pour voir l'erreur : docker compose logs --tail 80 reunion" >&2
exit 1
