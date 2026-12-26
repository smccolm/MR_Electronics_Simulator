#!/usr/bin/env bash
set -eu
clang-18 --target=wasm32 -std=c17 -Werror -Wall -O2 -ffreestanding -nostdlib \
    -Wl,--no-entry -Wl,--export-memory -Wl,--initial-memory=262144 -Wl,--max-memory=262144 \
    -Wl,--strip-all workers/Firmware/assembler.c -o "$1"
sha256sum "$1"
