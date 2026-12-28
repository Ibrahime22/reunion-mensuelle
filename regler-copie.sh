#!/usr/bin/env bash
# Règle la copie chiffrée de chaque nuit HORS du serveur, puis l'essaie tout de suite.
#
#   cd ~/ReunionMensuelle
#   ./regler-copie.sh
#
# Le script pose quelques questions (les secrets ne s'affichent pas à l'écran) et les écrit dans le fichier .env.
# Stockage conseillé : Oracle Object Storage (gratuit jusqu'à 20 Go, dans le même compte Oracle que le serveur).
# Tout autre stockage compatible S3 convient aussi (Backblaze B2, Cloudflare R2, Wasabi…).
set -euo pipefail

DOSSIER="$(cd "$(dirname "$0")" && pwd)"
cd "$DOSSIER"
erreur() { echo "ERREUR : $*" >&2; exit 1; }
[ -f .env ] || erreur "lancez ce script dans le dossier du serveur (celui qui contient le fichier .env)."
docker() { if command docker info >/dev/null 2>&1; then command docker "$@"; else sudo docker "$@"; fi; }

# Remplace (ou ajoute) une ligne CLE=valeur dans .env, sans afficher la valeur.
ecrire() {
  local cle="$1" valeur="$2" temp
  case "$valeur" in *"'"*) erreur "$cle ne doit pas contenir d'apostrophe ('). Rien n'a été changé dans .env." ;; esac
  temp="$(mktemp)"
  grep -v -E "^$cle=" .env > "$temp" || true
  # Entre apostrophes : Docker prend la valeur telle quelle (espaces, $ et # compris).
  printf "%s='%s'\n" "$cle" "$valeur" >> "$temp"
  cat "$temp" > .env && rm -f "$temp"
}
secret() { # $1 = question ; la réponse ne s'affiche pas
  local v
  read -r -s -p "$1 : " v; echo >&2
  printf '%s' "$v"
}

echo
echo "=== Copie chiffrée hors du serveur ==="
echo "Chaque nuit, entre 2 h et 5 h (heure de Guinée), le serveur chiffre la base et l'envoie dans un stockage à part."
echo "Si le serveur tombe en panne ou est effacé, rien n'est perdu."
echo

# 1. Phrase secrète
echo "1. La phrase secrète chiffre les copies. Choisissez une phrase longue (au moins 5 mots)."
echo "   NOTEZ-LA SUR PAPIER et gardez-la en lieu sûr : sans elle, une copie ne peut pas être ouverte."
while true; do
  PHRASE="$(secret "   Phrase secrète")"
  [ ${#PHRASE} -ge 20 ] || { echo "   Trop courte : au moins 20 caractères." >&2; continue; }
  case "$PHRASE" in *"'"*) echo "   Sans apostrophe ('), s'il vous plaît." >&2; continue ;; esac
  CONFIRME="$(secret "   La même phrase, encore une fois")"
  [ "$PHRASE" = "$CONFIRME" ] && break
  echo "   Les deux phrases sont différentes. Recommencez." >&2
done

# 2. Stockage
echo
echo "2. Le stockage :"
echo "   1) Oracle Object Storage (conseillé, gratuit)"
echo "   2) Autre stockage compatible S3 (Backblaze B2, Cloudflare R2, Wasabi…)"
read -r -p "   Votre choix [1] : " CHOIX
CHOIX="${CHOIX:-1}"
if [ "$CHOIX" = "1" ]; then
  echo "   L'espace de noms (namespace) est affiché dans Oracle : Stockage › Buckets › votre bucket, ligne « Namespace »."
  read -r -p "   Espace de noms (namespace) : " ESPACE
  read -r -p "   Région [eu-marseille-1] : " REGION
  REGION="${REGION:-eu-marseille-1}"
  [ -n "$ESPACE" ] || erreur "l'espace de noms est vide."
  URL="https://$ESPACE.compat.objectstorage.$REGION.oraclecloud.com"
else
  read -r -p "   Adresse du stockage (ex. https://s3.eu-central-003.backblazeb2.com) : " URL
  read -r -p "   Région (ex. eu-central-003) : " REGION
fi
read -r -p "   Nom du bucket : " SEAU
[ -n "$SEAU" ] || erreur "le nom du bucket est vide."
echo "   Clé d'accès (Oracle : Profil › Clés secrètes client › « Access key »)."
read -r -p "   Clé d'accès : " CLE
SECRET_S3="$(secret "   Clé secrète (ne s'affiche pas)")"
[ -n "$CLE" ] && [ -n "$SECRET_S3" ] || erreur "la clé d'accès et la clé secrète sont obligatoires."

# 3. Écriture dans .env (copie de l'ancien fichier gardée)
cp .env ".env.avant-copie-$(date +%Y%m%d-%H%M)"
chmod 600 .env .env.avant-copie-* 2>/dev/null || true
ecrire SAUVEGARDE_PHRASE "$PHRASE"
ecrire SAUVEGARDE_S3_URL "$URL"
ecrire SAUVEGARDE_S3_SEAU "$SEAU"
ecrire SAUVEGARDE_S3_REGION "$REGION"
ecrire SAUVEGARDE_S3_CLE "$CLE"
ecrire SAUVEGARDE_S3_SECRET "$SECRET_S3"
unset PHRASE CONFIRME SECRET_S3
echo
echo "3. Réglages écrits dans .env. Redémarrage du site (quelques secondes)…"
docker compose up -d reunion >/dev/null

# 4. Essai immédiat
echo "4. Envoi d'une première copie pour vérifier…"
sleep 5
if docker compose exec -T reunion dotnet ReunionMensuelle.Serveur.dll copie-externe; then
  echo
  echo "C'est réglé : une copie part maintenant chaque nuit. Son état est visible dans le site : Paramètres › « Copie hors du serveur »."
  echo "Rappel : gardez la phrase secrète sur papier, en lieu sûr."
else
  echo
  echo "La copie n'a pas pu être envoyée (voir le message ci-dessus). Vérifiez le nom du bucket, l'espace de noms,"
  echo "la région et les deux clés, puis relancez ./regler-copie.sh. Le site, lui, fonctionne normalement."
  exit 1
fi
