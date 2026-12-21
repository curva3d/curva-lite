#!/bin/bash
# Builds the Rust core for Mac, target/release/libcurvalite.dylib: one file for Macs with an Apple processor and with an
# Intel one. Runs on a Mac only. Then: dotnet build rhino/CurvaLite/CurvaLite.csproj -c Release
set -euo pipefail
cd "$(dirname "$0")/.."

# The files that go out must not name the folders of whoever builds them.
separator=$(printf '\037')
export CARGO_ENCODED_RUSTFLAGS="--remap-path-prefix=$PWD=curva-lite${separator}--remap-path-prefix=${CARGO_HOME:-$HOME/.cargo}=cargo"

parts=()
for target in aarch64-apple-darwin x86_64-apple-darwin; do
    rustup target add "$target"
    cargo build --release --locked --target "$target" -p curvalite-ffi
    parts+=("target/$target/release/libcurvalite.dylib")
done
mkdir -p target/release
core=target/release/libcurvalite.dylib
lipo -create "${parts[@]}" -output "$core"
# Rust writes the folder of the build in the file as its name.
install_name_tool -id @rpath/libcurvalite.dylib "$core"
# "-" signs without a name. A Mac with an Apple processor loads nothing without at least this. It is not the signature of
# a known developer: docs/mac.md says what that means.
codesign --force --sign - "$core"
codesign --verify --strict "$core"
lipo "$core" -verify_arch arm64 x86_64
if grep -aq "$HOME" "$core"; then
    echo "The core names a folder of this computer." >&2
    exit 1
fi
echo "$PWD/$core"
