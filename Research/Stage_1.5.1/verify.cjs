// Checks the committed measurements, independent of target/ and the desktop.
const assert=require('node:assert/strict')
const fs=require('node:fs'), path=require('node:path')
const {parse,analyze}=require('./analyze.cjs')
require('./analyze.test.cjs')
const read=name=>parse(fs.readFileSync(path.join(__dirname,'data',name+'.csv'),'utf8'))
const count=(a,f)=>a.filter(f).length
const sum=(a,k)=>a.reduce((s,r)=>s+r[k],0)
function ranks(a,k){
    const sorted=a.map(r=>r[k]).sort((x,y)=>x-y)
    return [.5,.95,.99,1].map(p=>sorted[Math.ceil(sorted.length*p)-1]).join('/')
}
const guard=read('guard')
assert.equal(guard.length,36)
assert(guard.every(g=>g.ok==='true'&&g.clean==='true'&&g.restored==='true'&&g.exit===0))
console.log('guard ms',ranks(guard,'recoveryMs'))
const sim=read('../race')
assert.equal(sim.length,256)
for(const sign of ['false','true']) for(const mode of ['last','linear','box','event']){
    const a=sim.filter(r=>r.reverse===sign&&r.mode===mode)
    assert.equal(sum(a,'n'),64000)
    console.log(sign,mode,sum(a,'down'),sum(a,'complete'),Math.max(...a.map(r=>r.maxError)))
}
const hit=read('hit')
assert.equal(hit.length,384)
for(const r of hit){
    const callback=r.method!=='hole'&&r.queryThread==='host'
    const exact=r.method==='transparent'&&callback
    assert.equal(r.callback,+callback)
    assert.equal(r.recipient,Number(exact||r.method==='hole'))
    if(exact)assert.equal(r.error,0)
}
const planned=read('send'),log=read('delivery')
assert.equal(planned.length,576);assert.equal(sum(planned,'posted'),1440)
assert.equal(log.length,1440)
assert.equal(count(log,r=>r.observed===2&&r.moveLeft===0&&r.held),300)
for(const p of planned){
    const a=log.filter(r=>r.run===p.run&&r.policy===p.policy&&r.schedule===p.schedule&&r.path===p.path)
    assert.equal(a.length,p.posted)
    if(!a.length)continue
    assert.deepEqual(a.map(r=>r.edge),[0,1,2])
    assert.deepEqual(a.map(r=>r.observed),p.fault<=2?[1,0,0]:[1,2,3])
    assert.deepEqual(a.map(r=>r.abort),p.fault<=2?[0,1,1]:[0,0,0])
    assert.equal(a[2].held,0)
    if(p.policy===1)assert(a.every(r=>r.observed===0||r.error===0))
}
for(const m of [0,1])for(const s of [0,1,2]){
    const a=log.filter(r=>r.policy===m&&r.schedule===s)
    const good=a.filter(r=>r.edge===0&&r.path%8>2).filter(r=>a.filter(e=>r.run===e.run&&r.path===e.path).every(e=>e.error===0))
    console.log('packet',m,s,count(a,r=>!r.edge&&r.error===0),good.length,Math.max(...a.map(r=>r.error)),ranks(a,'lagUs'))
}
const comp=read('composition')
assert.equal(comp.length,249)
assert(comp.every(r=>r.sourceW===360&&r.sourceH===196))
const threshold=read('threshold')
assert.equal(threshold.length,216)
for(const r of threshold.filter(r=>r.phase==='closed')){
    const background=['glass','small','plain','alpha'].includes(r.caseId)&&r.width<180
    assert([r.left,r.center,r.right].every(color=>color===(background?5:2)))
}
const swap=read('swap'),repair=read('repair')
assert.equal(swap.length,72);assert.equal(repair.length,54)
assert(swap.every(r=>r.first===1&&r.second===1&&r.pre===1&&r.opened===3))
assert(repair.every(r=>r.closed===5&&r.first===r.second&&r.first===(r.method==='pulse'?1:5)))
for(const method of ['cold','parallel','standby','pulse']){
    const a=swap.filter(r=>r.method===method)
    assert.equal(a.length,18)
    console.log(method,ranks(a,'swapUs'),ranks(a,'flushUs'),ranks(a.map(r=>({total:r.swapUs+r.flushUs})),'total'))
}
for(let i=1;i<=3;i++){
    const result=analyze('synthetic',10000000,0,read('smoke'+i+'-frames'),[],read('smoke'+i+'-b'))
    assert.equal(result.exact,39);assert.equal(result.physical,'NOT_TESTED')
}
for(const [file,n] of [['bridge',90],['occluded',156],['aperture',216]]){
    const rows=read(file)
    assert.equal(rows.length,n)
    if(file==='bridge')assert(rows.every(r=>r.nested===r.full))
    if(file==='occluded'){
        assert(rows.every(r=>r.nested===r.want&&r.covered===1))
        assert.equal(count(rows,r=>r.direct===r.want),72)
    }
    if(file==='aperture')assert(rows.every(r=>r.nested===-1&&r.direct===-1))
    console.log(file,'no sample',count(rows,r=>r.nested===-1),'correct',count(rows,r=>r.nested===(r.want??r.full)))
}
assert.equal(read('visibility')[0].after,-1)
const cap=read('capture'),frames=cap.filter(r=>r.ordinal>0)
assert.equal(new Set(cap.map(r=>r.run+','+r.phase)).size,51)
assert.equal(count(cap,r=>r.op<=1&&r.ordinal===0),12)
assert.equal(count(cap,r=>r.ordinal===1&&r.ownedOverMarker),12)
assert.equal(frames.length,44)
assert(frames.every(r=>r.op>=3&&r.color===5-r.op))
console.log('WGC elapsed/operation/age, negative',ranks(frames.filter(r=>r.ordinal===1),'elapsedUs'),ranks(frames,'sampleUs'),ranks(frames,'ageUs'),count(frames,r=>r.ageUs<0),Math.min(...frames.map(r=>r.ageUs)))
console.log('Archive verified')
