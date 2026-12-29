# drall.sh label settings
L=$1; for c in 303 612 613; do echo "$L-$c $c-bridge 0"; done | xargs -P 3 -L1 bash -c 'bash /tmp/dr.sh $0 $1 $2 '${3:-240}' "'"$2"'"'
cat /tmp/dr-$L-*.txt | grep -ao "DRILL [0-9]* [GBKS][A-Z]* after [0-9.]*" | awk '{n[$3]++;s[$3]+=$5;t++} END{printf "'$L': %d demons",t; for(k in n) printf "  %s %d (%.0f%%, %.0fs)",k,n[k],100*n[k]/t,s[k]/n[k]; print ""}'
