const assert=require('node:assert/strict')
const fs=require('node:fs'),path=require('node:path')
const {parse}=require('../Stage_1.5.2/analyze.cjs')
const root=path.join(__dirname,'data'),read=n=>parse(fs.readFileSync(path.join(root,n+'.csv'),'utf8'))
const count=(a,f)=>a.filter(f).length
for(const f of fs.readdirSync(root)){
 const content=fs.readFileSync(path.join(root,f),'utf8')
 if(f.endsWith('.json')){JSON.parse(content);continue}
 assert.ok(f.endsWith('.csv'))
 const rows=content.trim().split(/\r?\n/)
 assert.ok(rows.every(r=>r.split(',').length===rows[0].split(',').length),f)
}
const guard=read('guard')
assert.equal(guard.length,56)
assert.ok(guard.every(r=>[r.ok,r.clean,r.restoredA,r.restoredB].every(x=>x==='true')))
assert.equal(count(guard,r=>r.forced==='true'&&r.mode==='fault'),3)
assert.equal(count(guard,r=>r.replaced==='true'&&r.mode==='life'),3)
assert.equal(read('life').length,18)
assert.ok(read('life').every(r=>r.hit===1&&r.ok===1&&r.color===r.want))
assert.ok(read('ordinary').every(r=>!r.open&&!r.closed&&!r.side))
assert.ok(read('band').some(r=>r.open&&r.closed&&r.side&&r.color===5395))
for(const [g,want] of [['base',[47,0,48,28]],['paired',[48,27,47]]]){
 const t=read(g+'-trials'),e=read(g+'-events')
 assert.equal(t.length,48*want.length);assert.equal(e.length,208*want.length)
 assert.ok(t.every(r=>r.hit===1&&r.side===1&&r.err===0&&r.preErr>0&&r.selected&&r.free&&r.held&&r.focus))
 assert.ok(e.every(r=>r.version===r.id&&r.received>=r.send&&r.received<=r.ack))
 assert.equal(count(t,r=>r.preHit===1),8*want.length)
 for(const row of t){
  const messages=e.filter(x=>x.mode===row.mode&&x.id===row.id)
  const extra=row.id%3
  const action=['cancel','wheel','menu'][extra]
  assert.equal(row[action],1)
  const expected=[513,512,514,...[[513,31],[522],[123]][extra]]
  assert.deepEqual(messages.map(x=>x.msg),expected)
  assert.equal(row.sent,expected.length)
  assert.equal(row.received,row.sent)
  assert.equal(row.bound,row.sent)
  for(const m of messages){
   if(m.msg===513)assert.equal(m.focus,1)
   if(m.msg===513||m.msg===512)assert.equal(m.capture,1)
   if(m.msg===514||m.msg===31)assert.equal(m.capture,0)
  }
 }
 assert.deepEqual((g==='base'?'ABCD':'CDE').split('').map(m=>count(t,r=>r.mode[0]===m&&r.want===r.color)),want)
}
const trace=read('motion')
for(const [mode,joint,strict] of [['motion',37,0],['fenced',385,202],['joined',432,2],['paced',432,13]]){
 const a=trace.filter(t=>t.mode===mode)
 assert.equal(a.length,432)
 assert.ok(a.every(t=>t.version===t.id&&!t.err&&t.focus&&t.receive>=t.send&&t.send>=t.ready))
 assert.equal(count(a,t=>t.msg===513&&t.hit&&t.after),36)
 assert.equal(count(a,t=>t.msg===512&&t.held===t.slot&&t.after),360)
 assert.equal(count(a,t=>t.msg===514&&t.selection>0&&!t.after),36)
 const same=t=>t.id===t.seen&&t.want===t.color
 assert.equal(count(a,same),joint)
 assert.equal(count(a,t=>same(t)&&t.commit<=t.stamp&&t.stamp<=t.frameRead&&t.frameRead<=t.send),strict)
 const down=a.filter(t=>t.msg===513)
 assert.equal(count(down,same),['joined','paced'].includes(mode)?36:0)
 assert.equal(count(down,t=>same(t)&&t.commit<=t.stamp&&t.stamp<=t.frameRead&&t.frameRead<=t.send),mode==='paced'?2:0)
 if(mode==='paced')assert.ok(a.every(t=>t.displayed===-1&&t.vblank>t.eligible&&t.stamp<=t.send))
}
const rays=read('race-rays')
assert.equal(rays.length,237)
assert.ok(rays.every(r=>r.hit===1&&r.stable===1&&r.end>=r.t))
const steps=read('race-steps')
for(const [mode,total,latest,seen,timed] of [['early',121,99,0,0],['follow',116,0,115,97]]){
 const points=rays.filter(p=>p.mode===mode)
 assert.equal(points.length,total)
 const results=points.map(p=>{
  const run=steps.filter(s=>s.mode===mode&&s.run===p.run)
  assert.equal(run.length,180)
  const same=f=>f?.cx===p.cx&&f?.cy===p.cy
  const readBy=f=>f.read<=p.t&&f.seen>0
  const submitted=run.findLast(f=>f.commit<=p.t)
  const version=f=>run.find(r=>r.id===f?.seen)
  const observed=version(run.findLast(readBy))
  const stamped=version(run.findLast(f=>readBy(f)&&f.stamp>=0&&f.stamp<=p.t))
  return [same(submitted),same(observed),same(stamped)]
 })
 assert.deepEqual([0,1,2].map(i=>count(results,x=>x[i])),[latest,seen,timed])
 assert.ok(results.every(([a,b])=>!(a&&b)))
}
console.log('Stage 1.7 data verified: 56 guarded runs, 336 editor trials, 1728 motion events, 237 independent rays')
