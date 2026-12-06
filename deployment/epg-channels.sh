#!/bin/sh
# Builds the channel list for the TV guide container (iptv-org/epg), run by the "epg-init" service in
# docker-compose.yml before the guide starts. It merges iptv-org's ready-made channel files for the free US
# services (EPG_SITES), and gives channels without a guide id one made from their name ("00s Replay" ->
# "00sReplay.us@SD"), the same pattern iptv-org's playlists use, so Jellyfin can match them to the live channels.
set -eu

OUT=/epg/public/channels.xml
BASE=https://raw.githubusercontent.com/iptv-org/epg/master/sites
SITES="${EPG_SITES:-pluto.tv/pluto.tv_us xumo.tv/xumo.tv}"
TMP="$(mktemp)"

for site in $SITES; do
  if wget -q -O - "$BASE/$site.channels.xml" | grep '<channel ' >> "$TMP"; then
    echo "[epg-init] added $site"
  else
    echo "[epg-init] couldn't download $site (skipped)"
  fi
done

if [ ! -s "$TMP" ]; then
  # Offline: keep the previous list if there is one.
  [ -f "$OUT" ] && { echo "[epg-init] keeping the existing channel list"; exit 0; }
  echo "[epg-init] no channels downloaded"
  printf '<?xml version="1.0" encoding="UTF-8"?>\n<channels>\n</channels>\n' > "$OUT"
  exit 0
fi

{
  echo '<?xml version="1.0" encoding="UTF-8"?>'
  echo '<channels>'
  awk '{
    if (match($0, /xmltv_id=""/)) {
      name = $0
      sub(/^.*">/, "", name); sub(/<\/channel>.*$/, "", name)
      gsub(/&amp;/, "", name); gsub(/[^A-Za-z0-9]/, "", name)
      if (name != "") sub(/xmltv_id=""/, "xmltv_id=\"" name ".us@SD\"")
    }
    print
  }' "$TMP"
  echo '</channels>'
} > "$OUT.tmp"
mv "$OUT.tmp" "$OUT"
rm -f "$TMP"
echo "[epg-init] $(grep -c '<channel ' "$OUT") channels in the guide list"
