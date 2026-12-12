#!/bin/sh
# From a fresh launch: title -> main menu -> Quick Fight -> red corner -> default boxers -> random venue -> Fight!
# Usage: tools/quickfight.sh   (the game must have been launched by deploy.sh or launch.ps1)
T=/c/Users/Nitropc/code/mods/undisputed/tools
$T/waitfor.sh "Pulsa un|Press any" 150 >/dev/null || exit 1
sleep 2; python $T/keys.py enter:120
$T/waitfor.sh "Quick Fight|Pelea R" 60 >/dev/null || exit 1
sleep 1; python $T/keys.py enter
$T/waitfor.sh "Side select|Selecci.n de lado|lado" 60 >/dev/null || exit 1
sleep 2; python $T/keys.py left wait:1500 enter
$T/waitfor.sh "overall|general|media" 90 >/dev/null || exit 1
sleep 1; python $T/keys.py enter wait:2500 enter wait:3000 right wait:1000 enter wait:2500 enter wait:3500 enter wait:3000
$T/waitfor.sh "Rules|Reglas" 60 >/dev/null || exit 1
python $T/keys.py enter
echo "fight starting"
