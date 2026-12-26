const fs=require('node:fs'),assert=require('node:assert/strict')
const {parse}=require('../Stage_1.5.1/analyze.cjs')
const data=name=>parse(fs.readFileSync(__dirname+'/data/'+name+'.csv','utf8'))
const sum=(rows,key)=>rows.reduce((n,r)=>n+r[key],0)
const q=(xs,k=.5)=>xs.sort((a,b)=>a-b)[Math.ceil(xs.length*k)-1]
const stats=xs=>[.5,.95,.99,1].map(k=>+q(xs,k).toFixed(2))
const group=(rows,id)=>Object.values(Object.groupBy(rows,id))
const proof=data('proof'),stress=data('stress'),edit=data('edit')
const guard=data('guard')
assert.equal(guard.length,28)
assert.ok(guard.every(g=>g.clean==='true'&&g.forced==='false'&&
    (g.gone==='true'?g.mode==='close':g.restored==='true')))
assert.equal(guard.filter(g=>g.ok==='false').length,1)
const smoke=data('smoke'),trace=require('./data/smoke.json')
assert.equal(trace.physical,'NOT_TESTED')
assert.equal(smoke.length,trace.frames)
assert.equal(smoke.filter(s=>s.hit===2).length,trace.hitConfirmed)
assert.ok(smoke.every(f=>f.px-f.bx===Math.floor((f.px-f.left)*360/f.width)&&
    f.py-f.by===Math.floor((f.py-f.top)*196/f.height)&&f.hole===1&&f.next===1))
console.log('archived smoke hits',trace.hitConfirmed,'of',smoke.length,trace.hitStatus)
assert.equal(sum(proof,'bad'),0)
assert.equal(stress.length,180)
for(const r of stress){
 assert.equal(r.received,130)
 assert.equal(r.badSnapshot,0)
 assert.equal(r.cancel,+!!r.fault)
 assert.equal(r.applied,r.cancel?r.cut:r.received)
}
assert.equal(edit.length,96)
for(const r of edit){
 assert.equal(r.wideUp,r.hi*65536+r.lo)
 assert.equal(r.wideDown%65536,r.caret)
 assert.equal(r.released,1)
 assert.equal(r.sent,r.cancelled?65:130)
 assert.equal(r.exact,+(!r.cancelled&&r.caret===r.start&&r.lo===r.start&&r.hi===r.end))
}
console.log('EDIT exact/cancelled',sum(edit,'exact'),sum(edit,'cancelled'),'age(us)',stats(stress.map(r=>r.ageUs)))
const layers=data('layers'),metrics=data('metrics'),gpu=data('gpu')
assert.equal(layers.length,4080)
assert.equal(metrics.length,12)
assert.ok(gpu.every(g=>metrics.some(m=>['run','group','bridge','n'].every(k=>g[k]===m[k]))))
for(const n of [1,4])for(const b of [0,1]){
 const select=r=>r.n===n&&r.bridge===b
 const rows=layers.filter(select),cost=metrics.filter(select),load=gpu.filter(select)
 const steps=group(rows,r=>[r.run,r.step,r.slot]).map(set=>{
    assert.deepEqual(set.map(r=>r.sample),[0,1,2,3])
    const valid=set.filter(r=>r.color>=0&&(r.screen||(r.captureAgeUs>=0&&r.captureAgeUs<=r.elapsedUs)))
    const last=valid.at(-1),first=valid.find(r=>r.color===r.want)
    return {...set[0],ok:last?.color===set[0].want,missing:!last,delay:first?.elapsedUs}
 })
 assert.equal(steps.length,102*n)
 const phase=group(steps,r=>r.phase).map(a=>a[0].phase+'='+a.filter(r=>r.ok).length+'/'+a.length+'~'+a.filter(r=>r.missing).length).join(' ')
 const hits=steps.filter(r=>r.delay!=null)
 const fresh=steps.filter(r=>r.ok).length
 console.log({n,b,fresh,missing:steps.filter(r=>r.missing).length,total:steps.length,hits:hits.length,
    runs:[1,2,3].map(i=>steps.filter(r=>r.run===i&&r.ok).length),
    observedMs:stats(hits.map(r=>r.delay/1000)),apiUs:stats(steps.filter(r=>r.slot===0).map(r=>r.apiUs)),
    cpu:stats(cost.map(r=>100*r.cpuUs/r.elapsedUs)),mem:stats(cost.map(r=>r.working/1048576)),
    samples:load.length,gpu:stats(load.map(r=>r.gpu)),vram:stats(load.map(r=>r.vramMiB))})
 console.log(phase)
 for(const key of ['popup','dismiss','update','repair','replace','overlap']){
    const a=steps.filter(r=>r.phase===key&&r.slot===(key==='replace'?3:0))
    if(a.length)console.log(key,a.filter(r=>r.ok).length,a.length,a.filter(r=>r.missing).length)
 }
}
const crash=data('crash')
const routes=[...data('direct'),...data('peers')]
assert.equal(routes.length,87)
for(const kind of [0,1,2,3,4,5,6,7]){
 const a=routes.filter(r=>r.kind===kind)
 const attempted=a.flatMap(r=>[r.drag,r.wheel]).filter(x=>x!==1)
 assert.ok(a.every(r=>r.sameRect===1&&(!r.bind?r.commit===0&&r.drop===0:r.surface===r.bind)))
 console.log('DComp',kind,'attached/denied/asked',attempted.filter(x=>!x).length,attempted.filter(x=>x===-2147024891).length,attempted.length,
 'image/total',a.filter(r=>r.last===2&&r.first===(r.mode?1:2)).length,a.length)
}
assert.equal(crash.length,42)
assert.ok(crash.every(r=>r.alive===+(r.step<4)&&r.exit===(r.alive?0:63)))
for(const a of group(crash,r=>r.run))console.log('crash',a.map(r=>r.color).join(''))
console.log('focus',layers.filter(r=>r.phase==='focus'&&r.step%2===r.slot&&r.focused).length,'/48')
for(const b of [0,1]){
 const samples=data('burst').filter(r=>r.bridge===b)
 assert.equal(samples.length,240)
 const blocks=samples.filter(r=>r.step===39)
 console.log('burst',b,'Z',sum(samples,'adjacent'),'of',samples.length,'content/submit/flush',stats(samples.map(r=>r.contentUs)),stats(samples.map(r=>r.submitUs)),stats(samples.map(r=>r.flushUs)),
 'CPU',stats(blocks.map(r=>100*r.cpuUs/r.totalUs)),'RAM',stats(blocks.map(r=>r.working/1048576)),'ms/step',stats(blocks.map(r=>r.totalUs/40000)))
}
