#!/bin/sh
# Knockdown / get-up test: Quick Fight with damage modifier 3.0, stand still until knocked down,
# then pulse both triggers. Usage: tools/kdtest.sh (after deploy.sh)
T=/c/Users/Nitropc/code/mods/undisputed/tools
$T/waitfor.sh "Pulsa un|Press any" 150 >/dev/null || exit 1
sleep 2; python $T/keys.py enter:120
$T/waitfor.sh "Quick Fight" 60 >/dev/null || exit 1
sleep 1; python $T/keys.py enter
$T/waitfor.sh "Side select" 60 >/dev/null || exit 1
sleep 2; python $T/keys.py left wait:1500 enter
$T/waitfor.sh "overall" 90 >/dev/null || exit 1
sleep 1; python $T/keys.py enter wait:2500 enter wait:3000 right wait:1000 enter wait:2500 enter wait:3500 enter wait:3000
$T/waitfor.sh "Rules" 60 >/dev/null || exit 1
python $T/keys.py up wait:500 up wait:500 up wait:500 up wait:500 right wait:300 right wait:300 right wait:300 right wait:300 right wait:300 right wait:300 right wait:300 right wait:300 right wait:600 down wait:400 down wait:400 down wait:400 down wait:600 enter
sleep 15; python $T/keys.py enter wait:5000 enter wait:5000 enter
python $T/keys.py ctrl+shift+g; $T/waitfor.sh "You are down" 300 >/dev/null || exit 1; sleep 25
echo done
