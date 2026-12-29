#!/bin/bash
# fetch.sh RUN : a finished GitHub test into $AB/raw/RUN, and compares its arms
AB=${AB:-$HOME/ab}; export AB; T=$(cd "$(dirname "$0")" && pwd); mkdir -p $AB/raw/$1; gh run download $1 -R brandendm/TerraBot -p "out-*" -D $AB/raw/$1; python3 $T/parse.py; python3 $T/arms.py $1 $2; python3 $T/deaths.py $1 14
