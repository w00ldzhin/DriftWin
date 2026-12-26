// Regression checks for this archived data set, not acceptance thresholds for future runs.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const read=name=>{
  const [head,...rows]=fs.readFileSync(path.join(__dirname,name+'.csv'),'utf8').trim().split(/\r?\n/)
  const keys=head.split(',')
  return rows.map(row=>Object.fromEntries(row.split(',').map((x,i)=>[keys[i],isNaN(x)?x:+x])))
}
const count=(arr,f)=>arr.filter(f).length
const routes=read('data/routes'),events=read('data/events'),samples=read('data/load')
assert.equal(routes.length,4800)
assert.equal(new Set(routes.map(r=>[r.batch,r.run,r.width,r.fast,r.step].join())).size,4800)
assert(routes.every(r=>r.post===0 && [43,59].includes(r.mask)))
assert.equal(count(routes,r=>r.leak),12)
assert.equal(count(routes,r=>r.mask===43&&r.step===0&&r.width===90&&!r.fast),12)
assert.equal(count(routes,r=>r.fixedZ===0),1)
for(const [series,modes] of [['matrix','ABC'],['focus','BD']]){
  for(const k of modes){
    const a=routes.filter(r=>r.batch===series && r.mode===k)
    assert.equal(a.length,960)
    assert.equal(count(a,r=>r.mask===59),k==='D'?960:957)
    const fast=a.filter(r=>r.fast&&r.step)
    assert.equal(fast.length,456)
    assert(fast.every(r=>k==='C'?r.pre>=5&&r.pre<=13:r.pre===-1))
    const slow=a.filter(r=>!r.fast&&r.step)
    assert.equal(count(slow,r=>r.pre===1),174)
    assert.equal(count(slow,r=>r.pre>=1&&r.pre<=3),456)
    const initial=a.filter(r=>!r.step)
    console.log(series,k,'all prior hits/exact',count(a,r=>r.pre>=0),count(a,r=>r.pre===0),'first hits',count(initial,r=>r.pre>=0))
  }
}
assert.equal(events.length,1680)
assert(events.every(e=>e.downs===1&&e.ups===1&&e.sent===2+e.moves&&e.changed>0&&!(e.mask&192)&&!!(e.mask&16)===!['cancel','captureLoss'].includes(e.group)))
assert.equal(events.reduce((n,e)=>n+e.sent,0),5280)
const motion=read('motion'),small=read('control').filter(x=>x.width<180)
assert.equal(motion.length,174)
assert(motion.every(r=>r.capture===1 && (!r.mask||r.mask===59)))
assert.equal(count(motion,r=>r.strategy===0&&r.post===0),87)
assert.equal(count(motion,r=>r.strategy===1&&r.post===0),3)
assert.equal(count(motion,r=>r.marker===0),24)
for(const phase of ['clean','closed','wait','refresh','rebind']){
  const a=small.filter(r=>r.phase===phase)
  assert.equal(a.length,48)
  assert(a.every(r=>r.nearBlue===r.centerBlue && r.centerBlue===Number(['clean','rebind'].includes(phase))))
}
const windows=read('windows'),cases=[...read('recovery'),...read('extra')]
assert.equal(windows.length,60);assert(windows.every(r=>r.pass===1))
assert.equal(cases.length,30);assert(cases.every(r=>r.ok==='true'))
const ms=cases.filter(r=>r.restored==='true').map(r=>r.recoveryMs).sort((a,b)=>a-b)
assert.equal(ms.length,27)
console.log('restore ms',...[.5,.95,.99,1].map(p=>ms[Math.ceil(p*ms.length)-1]))
console.log('load samples',samples.length)
for(const k of ['cpu','gpu','vramMiB']){
 const vals=samples.map(v=>v[k]).sort((a,b)=>a-b)
 console.log(k,vals[0],...[.5,.95,.99,1].map(p=>vals[Math.ceil(p*vals.length)-1]))
}
console.log('archive verified')
