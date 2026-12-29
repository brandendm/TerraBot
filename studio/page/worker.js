// Plays many fights for the test bench, one worker on each core.
importScripts('engine.js');
const ready = Mini.open();
onmessage = async m => { await ready;
  for (const [place, luck, side] of m.data.jobs) {
    const g = Mini.fight(place, luck), set = m.data.sets[side]; let s = g.see(), k = 0;
    for (; k < 280 && !s.dead && !s.out; k++) { g.press(g.think(set)); s = g.see() }
    postMessage({ place, luck, side, lived: !s.dead, lost: s.taken / s.max, kills: s.kills });
  } postMessage({ done: true }) };
