#!/bin/sh
# Builds dist/Nova.app: nova-mac as a Mac app, so it gets its own Microphone and Accessibility
# permissions instead of borrowing the terminal's.
#   scripts/mac-app.sh && open dist/Nova.app --stdout ~/Library/Logs/nova-mac.log --stderr ~/Library/Logs/nova-mac.log
set -e
cd "$(dirname "$0")/.."
app=dist/Nova.app
rm -rf "$app"
dotnet publish src/Nova.Mac -c Release -o "$app/Contents/MacOS"
cat > "$app/Contents/Info.plist" <<'EOF'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleIdentifier</key><string>app.hypernova.nova</string>
  <key>CFBundleName</key><string>Nova</string>
  <key>CFBundleExecutable</key><string>nova-mac</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>1.1.0</string>
  <key>LSUIElement</key><true/>
  <key>NSMicrophoneUsageDescription</key><string>Nova listens only while you hold Right Option.</string>
</dict></plist>
EOF
# macOS ties permissions to the signature, so the app is signed with the same certificate every
# build. The first build makes one, named "Nova Local", in the login keychain: it is good for
# signing on this Mac only, and only Apple's tools can use its key.
cert="Nova Local"
if ! security find-certificate -c "$cert" >/dev/null 2>&1; then
  echo "Making the \"$cert\" signing certificate (once)…"
  tmp=$(mktemp -d)
  trap 'rm -rf "$tmp"' EXIT # it holds the private key
  /usr/bin/openssl req -x509 -newkey rsa:2048 -nodes -days 3650 -subj "/CN=$cert" \
    -addext "keyUsage=critical,digitalSignature" -addext "extendedKeyUsage=critical,codeSigning" \
    -keyout "$tmp/key.pem" -out "$tmp/cert.pem" 2>/dev/null
  /usr/bin/openssl pkcs12 -export -inkey "$tmp/key.pem" -in "$tmp/cert.pem" -name "$cert" \
    -passout pass:nova -out "$tmp/cert.p12"
  security import "$tmp/cert.p12" -k ~/Library/Keychains/login.keychain-db -P nova -T /usr/bin/codesign
  echo "Type your Mac login password, so codesign can use it without asking each time:"
  security set-key-partition-list -S apple-tool:,apple: -s -l "$cert" ~/Library/Keychains/login.keychain-db >/dev/null
fi
codesign --force --deep --sign "$cert" "$app"
echo "Built $app"
