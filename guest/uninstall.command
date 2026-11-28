#!/bin/bash
launchctl bootout "gui/$(id -u)/com.macvm.tools" 2>/dev/null
rm -f "$HOME/Library/LaunchAgents/com.macvm.tools.plist"
rm -rf "$HOME/Library/Application Support/MacVMTools"
pkill -f MacVMTools 2>/dev/null
echo "Da go MacVM Tools. (Thu muc ~/MacVM-Share van giu nguyen.)"
