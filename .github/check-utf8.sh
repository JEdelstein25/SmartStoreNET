#!/usr/bin/env bash
# Fails when a tracked .cs, .cshtml or .js file under src/ is not valid UTF-8, and lists the
# offending files. The SDK compiler and browsers read these files as UTF-8, so a Latin-1 or
# CP1252 file turns its non-ASCII characters into U+FFFD (see migration issue #259).
# Re-save such a file as UTF-8, for example: iconv -f ISO-8859-1 -t UTF-8, and check each
# converted character.
#
# Files starting with a UTF-16 byte order mark (Visual Studio's _references.js) are allowed.
set -euo pipefail

# Known non-UTF-8 files that their owning section still has to fix. Remove an entry once the
# file is UTF-8.
excluded=(
  # Admin section (#18): byte 0xE5 sits in the key "E_Delet?File", which the other languages
  # spell with a Cyrillic "е" (CP1251 0xE5); picking an encoding changes which key it matches.
  src/Presentation/SmartStore.Web/Administration/Content/filemanager/lang/hu.js
  # Web API section (#22): CP1252 "€" and "ö" inside a string literal the sample client sends.
  src/Tools/SmartStore.WebApi.Client.JavaScript/smwapi-client.js
)

bad=()
while IFS= read -r -d '' file; do
  if printf '%s\n' "${excluded[@]}" | grep -Fxq "$file"; then
    continue
  fi
  bom=$(head -c 2 "$file" | od -An -tx1 | tr -d ' \n')
  if [ "$bom" = "fffe" ] || [ "$bom" = "feff" ]; then
    continue
  fi
  if ! iconv -f UTF-8 -t UTF-8 "$file" >/dev/null 2>&1; then
    bad+=("$file")
  fi
done < <(git ls-files -z -- 'src/**.cs' 'src/**.cshtml' 'src/**.js')

if [ ${#bad[@]} -gt 0 ]; then
  for file in "${bad[@]}"; do
    echo "::error file=$file::$file is not valid UTF-8"
  done
  echo "${#bad[@]} file(s) under src/ are not valid UTF-8; re-save them as UTF-8." >&2
  exit 1
fi
echo "All .cs, .cshtml and .js files under src/ are valid UTF-8."
