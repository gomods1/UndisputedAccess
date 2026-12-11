#!/bin/sh
# From a fresh launch: quick fight, skip the intros, throw in the towel in round 1: reaches the results screens fast.
T=/c/Users/Nitropc/code/mods/undisputed/tools
$T/quickfight.sh >/dev/null || exit 1
$T/waitfor.sh "Ring walk" 150 >/dev/null
python $T/keys.py wait:1500 enter wait:4000 enter wait:4000 enter wait:4000 enter >/dev/null
$T/waitfor.sh "Round 1 of [0-9]+. Fight" 120 >/dev/null || exit 1
python $T/keys.py wait:1000 tab wait:2000 down wait:700 enter wait:1500 enter >/dev/null
$T/waitfor.sh "Winner [A-Z]" 90 >/dev/null
echo results
