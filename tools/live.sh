#!/bin/bash
# live.sh FROM TO N: the newest N games of a machine as the page "Real games" wants them: games.txt, and the films and spots that belong to them. Older ones go.
F=$1; T=$2; rm -rf "$T"; mkdir -p "$T"; cd "$F" || exit 1; : > "$T/games.txt"; k=0
ls -t *.game 2>/dev/null | while read -r g; do n=${g%.game}; k=$((k+1)); if [ $k -le "${3:-9}" ]; then cat "$g" >> "$T/games.txt"; cp "$n "*.film "$n "*.lvl "$T/" 2>/dev/null; else rm -f "$g" "$n "*.film "$n "*.lvl; fi; done; du -sh "$T" | cut -f1
