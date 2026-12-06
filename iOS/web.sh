#!/bin/sh
# Xcode's "Web build" phase: the game's web build, made by dotnet publish in the game's folder (this folder's parent)
# and copied into the app as web/, where GameViewController serves it from. Android's build does the same
# (Android/build.gradle.kts). Needs the .NET 10 SDK with the wasm-tools workload, as the web build does.
set -eu

# Xcode runs this with a short PATH: dotnet is looked for where its installer and Homebrew put it.
for dir in "${DOTNET_ROOT:-}" "$HOME/.dotnet" /usr/local/share/dotnet /opt/homebrew/bin /usr/local/bin; do
    if [ -n "$dir" ] && [ -x "$dir/dotnet" ]; then
        PATH="$dir:$PATH"
        break
    fi
done
if ! command -v dotnet >/dev/null; then
    echo "error: dotnet not found. Install the .NET 10 SDK, then: sudo dotnet workload install wasm-tools"
    exit 1
fi

# A release build is the small one, as for the build that goes online: no names in a native crash.
small=false
if [ "${CONFIGURATION:-Debug}" = "Release" ]; then small=true; fi

cd "$SRCROOT/.."
dotnet publish -r browser-wasm -c Release -nologo -p:SmallDownload=$small

# bin/Release/<framework>/browser-wasm/AppBundle: the newest, should there be one for another .NET too.
bundle=$(ls -td bin/Release/*/browser-wasm/AppBundle 2>/dev/null | head -n 1)
if [ -z "$bundle" ] || [ ! -f "$bundle/version.txt" ]; then
    echo "error: dotnet publish made no web build under bin/Release"
    exit 1
fi
rsync -a --delete --exclude .stamp "$bundle/" "$TARGET_BUILD_DIR/$UNLOCALIZED_RESOURCES_FOLDER_PATH/web/"
