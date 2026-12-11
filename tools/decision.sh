#!/bin/sh
# 3-round quick fight at default damage, player blocks and brawls lightly: reaches round breaks and a decision.
T=/c/Users/Nitropc/code/mods/undisputed/tools
$T/waitfor.sh "Pulsa un|Press any" 150 >/dev/null || exit 1
sleep 2; python $T/keys.py enter:120
$T/waitfor.sh "Quick Fight" 60 >/dev/null || exit 1
sleep 1; python $T/keys.py enter
$T/waitfor.sh "Side select" 60 >/dev/null || exit 1
sleep 3; python $T/keys.py left wait:1500 enter
$T/waitfor.sh "overall" 90 >/dev/null || exit 1
sleep 1; python $T/keys.py enter wait:2500 enter wait:3000 right wait:1000 enter wait:2500 enter wait:3500 enter wait:3000
$T/waitfor.sh "Rules" 60 >/dev/null || exit 1
python $T/keys.py up wait:350 up wait:350 up wait:350 up wait:350 up wait:350 up wait:350 up wait:350 up wait:350 up wait:800
for i in 1 2 3 4 5; do python $T/keys.py left wait:250 >/dev/null; done
python $T/keys.py down wait:300 down wait:300 down wait:300 down wait:300 down wait:300 down wait:300 down wait:300 down wait:300 down wait:600 ctrl+shift+g wait:500 enter
sleep 15; python $T/keys.py enter wait:5000 enter wait:5000 enter
$T/waitfor.sh "Round 1 of [0-9]+. Fight" 120 >/dev/null || exit 1
for r in 1 2 3; do
  python $T/brawl.py 200 passive
  $T/waitfor.sh "Round [0-9]+ of [0-9]+. Fight|Fight over" 90 >/dev/null
  grep -q "Fight over" /s/steam/steamapps/common/Undisputed/UserData/UndisputedAccess/speech.log && break
done
echo decision-done
