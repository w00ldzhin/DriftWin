// Audit the published, anonymous Stage 1.6 corpus. Never query the desktop.
const fs=require('node:fs'),path=require('node:path')
const assert=require('node:assert/strict')
const {parse}=require('../Stage_1.5.2/analyze.cjs')
const {score}=require('./workspace.cjs')
const read=n=>fs.readFileSync(path.join(__dirname,'data',n),'utf8').replace(/^\uFEFF/,'')
const csv=n=>parse(read(n+'.csv')),json=n=>JSON.parse(read(n+'.json'))
const count=(a,k)=>a.filter(k).length
const sum=(a,k)=>a.reduce((n,r)=>n+r[k],0)
for(const f of fs.readdirSync(path.join(__dirname,'data'))){
 const s=read(f)
 if(f.endsWith('.json'))JSON.parse(s)
 else{
  assert.ok(f.endsWith('.csv'))
  const lines=s.trim().split(/\r?\n/),width=lines[0].split(',').length
  for(const row of lines)assert.equal(row.split(',').length,width,f)
 }
}
assert.deepEqual(['smoke','smokeLater','smokeOrdered'].map(n=>json(n).hitConfirmed),[13,0,13])
assert.equal(json('pad').hitB,2260)
assert.equal(json('ab').crossings,1)
assert.equal(json('fixed').groups.length,20)
assert.equal(count(json('fixed').groups,g=>g.status==='exact'),7)
assert.equal(sum(csv('zBefore'),'after'),229)
assert.equal(sum(csv('zAfter'),'exposed'),16)
assert.equal(sum(csv('zAfter'),'after'),0)
assert.deepEqual(json('boardFixed').groups.map(a=>a.counts.click||0),[4,0,8])
assert.equal(count(json('text').groups[0].detail.select,v=>v>0),3)
assert.equal(score(csv('workspace-pilot')).expected,3)
const multi=csv('workspace')
for(let i=1;i<=3;i++){
 const r=score(multi.filter(a=>a.run===i))
 assert.deepEqual([r.expected,r.fresh],[[39,13],[37,15],[35,16]][i-1])
 assert.deepEqual([r.hits,r.selected,r.focus,r.capture,r.free,r.menu,r.cancel],[0,42,42,42,42,6,6])
}
assert.ok(multi.every(t=>!t.side&&!t.after&&t.ansi!==t.wide&&t.length>0&&t.length===(t.wide>>16)-(t.wide&65535)))
const rays=csv('rays')
assert.equal(rays.length,126)
assert.equal(new Set(rays.map(r=>r.run+':'+r.step)).size,126)
for(const field of ['covered','aperture','child','side','exact','closed'])assert.equal(sum(rays,field),126)
for(const [n,m,expected] of [['compare',0,[24,63,67]],['graph',3,[28,54]]]){
 const rows=csv(n)
 for(const [i,want] of expected.entries()){
  const groups=Object.values(Object.groupBy(rows.filter(a=>a.mode===m+i),r=>[r.run,r.step]))
  assert.equal(groups.length,72)
  assert.ok(groups.every(g=>g.length===5))
  assert.equal(count(groups,g=>g.findLast(r=>r.color&&r.ageUs>=0&&r.ageUs<=r.elapsedUs)?.color===g[0].expected),want)
 }
}
for(const [n,expected] of [['pairs',[[38,54,32],[0,51,27]]],['prime',[[30,54,35],[1,51,36],[0,54,30]]]]){
 const rows=csv(n)
 for(const [mode,want] of expected.entries()){
  const groups=Object.values(Object.groupBy(rows.filter(a=>a.mode===mode),r=>[r.run,r.step]))
  assert.equal(groups.length,54)
  const match=(r,step)=>r?.color===[0x21,0x32,0x13][step%3]
  const mixed=r=>[0x11,0x12,0x22,0x23,0x31,0x33].includes(r.color)
  assert.deepEqual([count(groups,g=>g.some(mixed)),count(groups,g=>match(g.findLast(r=>r.color),g[0].step)),
    count(groups,g=>match(g.findLast(r=>r.color&&r.ageUs>=0&&r.ageUs<=r.elapsedUs),g[0].step))],want)
 }
}
const guard=csv('all-guard'),recovery=csv('recovery')
assert.equal(guard.length,61)
assert.equal(count(guard,r=>r.ok==='false'),6)
assert.ok(guard.every(r=>r.clean==='true'&&((r.restored==='true')!==(r.gone==='true'))))
assert.equal(recovery.length,18)
assert.ok(recovery.every(r=>r.ok==='true'&&(r.mode==='close'?r.gone==='true':
 r.visible===1&&r.captureFree===1&&r.focusRestored===1&&r.restored==='true')))
console.log('Verified the Stage 1.6 corpus including negative controls and cleanup')
