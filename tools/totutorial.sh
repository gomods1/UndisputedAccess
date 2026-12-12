#!/bin/sh
# From a fresh launch to the tutorial (Local tab, column 3).
T=/c/Users/Nitropc/code/mods/undisputed/tools
$T/waitfor.sh "Pulsa un|Press any" 150 >/dev/null || exit 1
sleep 2; python $T/keys.py enter:120
$T/waitfor.sh "Quick Fight|Pelea R" 60 >/dev/null || exit 1
sleep 1; python $T/keys.py e wait:1500 right wait:700 right wait:900 enter
$T/waitfor.sh "skip the tutorial|tutorial|Tutorial" 90 >/dev/null || exit 1
echo tutorial
