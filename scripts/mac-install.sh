#!/bin/sh
# Installs Nova to ~/Applications and starts it at every login (and again if it ever crashes).
# Log: ~/Library/Logs/nova-mac.log. To uninstall:
#   launchctl bootout gui/$(id -u)/app.hypernova.nova; rm -rf ~/Applications/Nova.app ~/Library/LaunchAgents/app.hypernova.nova.plist
set -e
cd "$(dirname "$0")/.."
scripts/mac-app.sh

id=app.hypernova.nova
agent=~/Library/LaunchAgents/$id.plist
launchctl bootout "gui/$(id -u)/$id" 2>/dev/null || true
pkill -x nova-mac && sleep 1 || true # a copy opened from Finder would keep the new one from starting
mkdir -p ~/Applications ~/Library/LaunchAgents ~/Library/Logs
rm -rf ~/Applications/Nova.app
cp -R dist/Nova.app ~/Applications/

cat > "$agent" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>Label</key><string>$id</string>
  <key>ProgramArguments</key><array><string>$HOME/Applications/Nova.app/Contents/MacOS/nova-mac</string></array>
  <key>RunAtLoad</key><true/>
  <key>KeepAlive</key><dict><key>SuccessfulExit</key><false/></dict>
  <key>ThrottleInterval</key><integer>30</integer>
  <key>ProcessType</key><string>Interactive</string>
  <key>StandardOutPath</key><string>$HOME/Library/Logs/nova-mac.log</string>
  <key>StandardErrorPath</key><string>$HOME/Library/Logs/nova-mac.log</string>
</dict></plist>
EOF
launchctl bootstrap "gui/$(id -u)" "$agent"
echo "Installed. Log: ~/Library/Logs/nova-mac.log"
