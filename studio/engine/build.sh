# Compiles the training engine for the page. Needs clang and wasm-ld.
cd "$(dirname "$0")"; clang --target=wasm32 -O3 -DNDEBUG -nostdlib -ffreestanding -fno-builtin-memset -fno-builtin-memcpy -Iinc -w -Wl,--no-entry -Wl,--export-all -Wl,--allow-undefined -Wl,--initial-memory=33554432 -Wl,--max-memory=536870912 web.c shim.c -o fight.wasm && ls -l fight.wasm
