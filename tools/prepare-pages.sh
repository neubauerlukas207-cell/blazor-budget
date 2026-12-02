#!/usr/bin/env bash
# Připraví publikovaný Blazor WebAssembly pro GitHub Pages pod podadresářem.
#   tools/prepare-pages.sh <publish/wwwroot> </blazor-budget/>
set -euo pipefail

root="${1:?chybí cesta k wwwroot}"
base="${2:?chybí base path, např. /blazor-budget/}"

# 1) aplikace neběží v kořeni domény – všechny relativní cesty i router se odvozují od <base>
sed -i "s|<base href=\"/\" />|<base href=\"${base}\" />|" "$root/index.html"
grep -q "<base href=\"${base}\" />" "$root/index.html" || { echo "base href se nepodařilo nastavit" >&2; exit 1; }

# 2) GitHub Pages nezná klientské routování: na neznámou adresu (/blazor-budget/rozpocty)
#    vrátí 404.html – kopie index.html, takže aplikace naběhne a router stránku najde
cp "$root/index.html" "$root/404.html"

# 3) bez .nojekyll by Jekyll zahodil složku _framework (začíná podtržítkem)
touch "$root/.nojekyll"

echo "připraveno pro ${base}: $(find "$root" -type f | wc -l) souborů"
