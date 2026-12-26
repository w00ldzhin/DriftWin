const {analyze}=require('./analyze.cjs')
const assert=require('node:assert/strict')
const frame={begin:5,commit:10,left:100,top:70,width:180,height:98,ptp:0,gesture:0,post:0,hit:2,held:0}
const down={qpc:120,age:0,event:513,raw:'mouse',ex:140,ey:90,lx:80,ly:40,held:1}
const up={...down,qpc:125,event:514,held:0}
const run=(events,frames=[frame],mode='physical')=>analyze(mode,1000,0,frames,[],events)
assert.equal(run([down,up]).pairs,1)
assert.equal(run([down]).unpaired,1)
assert.equal(run([up]).orphanUp,1)
assert.equal(run([{...down,lx:92},up]).wrong,1)
assert.equal(run([down], [frame,{...frame,begin:117,commit:119,left:98}]).uncertain,1)
assert.equal(run([down,up],[frame],'synthetic').physical,'NOT_TESTED')
assert.equal(run([down,{...up,event:533}]).cancelled,1)
assert.equal(run([]).physical,'INCOMPLETE')
assert.equal(run([{...down,event:522}]).wheelB,1)
console.log('9 analysis tests passed')
