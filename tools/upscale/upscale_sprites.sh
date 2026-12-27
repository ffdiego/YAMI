#!/usr/bin/env bash
# Reproducible sprite upscaling for the Enhanced look and feel (V49). See tools/upscale/README.md.
# Usage: tools/upscale/upscale_sprites.sh [DAT-PATH-PREFIX ...]      (default: j/duel)
# Env: DAT (default ../passion/data.dat), OUT (default data), WORK (default scratch/upscale),
#      GPU (Real-ESRGAN -g device id; default: the tool's choice).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../.." && pwd)"
# shellcheck source=pinned.env
source "$here/pinned.env"
dat="$(realpath "${DAT:-$root/../passion/data.dat}")"
out="$(realpath -m "${OUT:-$root/data}")"
work="$(realpath -m "${WORK:-$root/scratch/upscale}")"
tools="$root/scratch/upscale-tools"
if [ "$#" -eq 0 ]; then set -- j/duel; fi
for cmd in dotnet magick curl unzip sha256sum; do
    command -v "$cmd" >/dev/null || { echo "missing $cmd" >&2; exit 1; }
done

# 1. The pinned upscaler, verified by checksum.
zip="$tools/$(basename "$ESRGAN_URL")"
if [ ! -f "$zip" ]; then
    mkdir -p "$tools"
    curl -fsSL -o "$zip.part" "$ESRGAN_URL"
    mv "$zip.part" "$zip"
fi
echo "$ESRGAN_SHA256  $zip" | sha256sum -c --quiet -
bin="$tools/realesrgan-${ESRGAN_SHA256:0:12}"
if [ ! -x "$bin/realesrgan-ncnn-vulkan" ]; then
    rm -rf "$bin"; mkdir -p "$bin"
    unzip -q "$zip" -d "$bin"
    chmod +x "$bin/realesrgan-ncnn-vulkan"
fi

# 2. Inputs: the game's prepared sprites, transparent pixels bled from their neighbours (opaque PNGs).
rm -rf "$work"; mkdir -p "$work/native"
dotnet build "$root/src/YAMI.App" -c Release -nologo -v q >/dev/null
for prefix in "$@"; do
    dotnet "$root/src/YAMI.App/bin/Release/net10.0/YAMI.dll" "$dat" \
        --export-upscale-input="$work/native" --sprite-prefix="$prefix" | grep '^\[upscale\]'
done

# 3. Rule per sprite (tools/upscale/sprites.conf), grouped by model.
rule() {
    local path="$1" pattern model factor
    while read -r pattern model factor; do
        [[ -z "$pattern" || "$pattern" == \#* ]] && continue
        # shellcheck disable=SC2053
        if [[ "$path" == $pattern ]]; then echo "$model $factor"; return; fi
    done < "$here/sprites.conf"
    echo "realesrgan-x4plus-anime 2"
}
: > "$work/plan.tsv"
while IFS= read -r file; do
    rel="${file#"$work/native/"}"
    read -r model factor < <(rule "$rel")
    [ "$model" = skip ] && continue
    case "$factor" in 2|3|4) ;; *) echo "bad factor $factor for $rel" >&2; exit 1;; esac
    flat="${rel//\//__}"
    mkdir -p "$work/in/$model"
    cp "$file" "$work/in/$model/$flat"
    printf '%s\t%s\t%s\t%s\n' "$rel" "$model" "$factor" "$flat" >> "$work/plan.tsv"
done < <(find "$work/native" -name '*.png' | LC_ALL=C sort)

# 4. Upscale 4x once per model.
for dir in "$work"/in/*/; do
    model="$(basename "$dir")"
    mkdir -p "$work/x4/$model"
    echo "[upscale] $model: $(find "$dir" -name '*.png' | wc -l) sprite(s)"
    "$bin/realesrgan-ncnn-vulkan" -i "$dir" -o "$work/x4/$model" -n "$model" -s 4 -f png \
        -m "$bin/models" ${GPU:+-g "$GPU"} > "$work/x4/$model.log" 2>&1
done

# With some graphics cards a model gives noise or black, and the upscaler still says that all went well. Made small again, a good
# result is nearly the image it came from.
good() { # SOURCE RESULT WIDTH HEIGHT
    [ -f "$2" ] || return 1
    local difference
    difference="$(magick "$1" -alpha off \( "$2" -background black -alpha remove -alpha off -resize "$3x$4!" \) \
        -metric RMSE -compare -format '%[distortion]' info:)" || return 1
    awk -v d="$difference" 'BEGIN { exit !(d ~ /^[0-9.]/ && d + 0 < 0.2) }'
}
broken=0

# 5. Final factor at the exact multiple of the original size, into OUT at the DAT path (.png).
manifest="$out/upscale-manifest.tsv"
mkdir -p "$out"
{
    echo "# tools/upscale/upscale_sprites.sh; upscaler sha256 $ESRGAN_SHA256; $(magick -version | sed -n 1p)"
    printf '# path\tmodel\tfactor\tinput-sha256\toutput-sha256\n'
} > "$manifest.part"
while IFS=$'\t' read -r rel model factor flat; do
    read -r width height < <(magick identify -format '%w %h\n' "$work/native/$rel")
    dest="$out/$rel"
    if ! good "$work/native/$rel" "$work/x4/$model/$flat" "$width" "$height"; then
        echo "[upscale] broken, left as the original: $rel"
        rm -f "$dest"; broken=$((broken + 1)); continue
    fi
    mkdir -p "$(dirname "$dest")"
    magick "$work/x4/$model/$flat" -filter Lanczos -resize "$((width * factor))x$((height * factor))!" \
        -strip -define png:exclude-chunks=date,time "$dest"
    printf '%s\t%s\t%s\t%s\t%s\n' "$rel" "$model" "$factor" \
        "$(sha256sum < "$work/native/$rel" | cut -c1-64)" "$(sha256sum < "$dest" | cut -c1-64)" >> "$manifest.part"
done < "$work/plan.tsv"
mv "$manifest.part" "$manifest"
total="$(wc -l < "$work/plan.tsv")"
if [ "$broken" -gt $((total / 10)) ]; then
    echo "$broken of $total images are broken. Do not make a pack of them: update the graphics driver, or choose another card with GPU=0, 1..." >&2
    exit 1
fi
echo "[upscale] $((total - broken)) sprite(s) -> $out (manifest: $manifest)"
