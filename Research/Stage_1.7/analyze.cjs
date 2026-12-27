const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const {parse}=require('../Stage_1.5.2/analyze.cjs')
const group=process.argv[2]||'base'
const read=n=>parse(fs.readFileSync(path.join(__dirname,'data',group+'-'+n+'.csv'),'utf8'))
const trials=read('trials'),frames=read('frames'),load=read('load'),events=read('events')
const q=a=>a.length?[.5,.95,.99,1].map(p=>+a.sort((x,y)=>x-y)[Math.ceil(a.length*p)-1].toFixed(2)):[]
const good=t=>t.hit&&t.side&&!t.err&&t.selected&&t.held&&t.focus&&t.free&&t.received===t.sent&&t.bound===t.sent&&t.sent===(t.id%3?4:5)&&!!t.menu&&!!t.cancel&&!!t.wheel
const output=t=>t.submit>=0&&t.outStamp>=t.submit&&t.outStamp<=t.outRead&&t.outRead<=t.attempt
const causal=t=>['A','B'].every(i=>t['src'+i]>=t['request'+i]&&t['src'+i]<=t['read'+i]&&t['read'+i]<=t.submit)
const pair=(f,t)=>f.color>0&&((f.color&255)===(t.want&255))!==((f.color>>8)===(t.want>>8))
const results=[]
for(const m of group==='base'?'ABCD':'CDE'){
 const subset=a=>a.filter(r=>r.mode.startsWith(m))
 const rows=subset(trials),ev=subset(events),gpu=subset(load),obs=subset(frames)
 assert.equal(rows.length,48)
 const last=rows.filter(t=>t.id===12)
 const cnt=f=>rows.filter(f).length
 const samples=t=>obs.filter(r=>r.mode===t.mode&&r.id===t.id)
 for(const t of rows){
  const e=ev.filter(r=>r.mode===t.mode&&r.id===t.id)
  assert.equal(e.length,t.sent)
  assert.equal(e.filter(r=>r.received>=r.send&&r.received<=r.ack).length,t.received)
  assert.equal(e.filter(r=>r.version===t.id).length,t.bound)
  const a=samples(t)
  assert.equal(a.findLast(r=>r.color>0)?.color||0,t.color)
  assert.equal(a.filter(r=>r.submit>=0).at(-1)?.submit??-1,t.submit)
  assert.equal(e[0].send>=t.start+t.attempt-1,true)
 }
 const both=t=>good(t)&&t.color===t.want&&t.submit>=0
 const r={method:m,hit:cnt(t=>t.hit),preHit:cnt(t=>t.preHit),preCorrect:cnt(t=>t.preHit&&!t.preErr),
  preError:q(rows.map(t=>t.preErr)),err:q(rows.map(t=>t.err)),interaction:cnt(good),events:ev.length,delivered:ev.filter(e=>e.received>0).length,
  down:ev.filter(r=>r.msg===513&&r.capture&&r.focus).length,
  wheel:cnt(t=>t.wheel===1),menu:cnt(t=>t.menu===1),cancel:cnt(t=>t.cancel===1),
  pair:cnt(t=>t.color===t.want),joint:cnt(both),output:cnt(t=>both(t)&&output(t)),chain:m<'C'?null:cnt(t=>both(t)&&output(t)&&causal(t)),
  split:cnt(t=>samples(t).some(f=>pair(f,t))),stale:cnt(t=>t.color&&t.color!==t.want),missing:cnt(t=>!t.color),
  noSubmit:cnt(t=>t.submit<0),later:cnt(t=>t.outStamp>t.outRead),
  futureSource:cnt(t=>t.srcA>t.readA||t.srcB>t.readB),noFrame:obs.filter(r=>!r.color).length,probes:obs.filter(r=>r.color>=0).length,
  commits:obs.filter(r=>r.submit>=0).length,series:last.map(u=>cnt(t=>t.mode===u.mode&&both(t))),
  latency:q(rows.filter(both).map(t=>t.outRead)),submit:q(rows.filter(t=>t.submit>=0).map(t=>t.submit)),
  fence:q(rows.filter(t=>t.submit>=0).map(t=>t.fence-t.submit)),
  src:q(rows.flatMap(t=>['A','B'].filter(i=>t['read'+i]>=0).map(i=>t['src'+i]-t['request'+i]))),
  receive:q(rows.flatMap(t=>['A','B'].filter(i=>t['read'+i]>=0).map(i=>t['read'+i]-t['request'+i]))),
  skew:q(rows.filter(t=>t.readA>=0&&t.readB>=0).map(t=>Math.abs(t.srcA-t.srcB))),
  input:q(ev.filter(r=>r.received>0).map(r=>r.received-r.send)),
  cpu:q(last.map(t=>100*t.cpu/t.duration)),ram:q(last.map(t=>t.ram/1048576)),steps:q(last.map(t=>12e6/t.duration)),
  gpuN:gpu.length,gpu:q(gpu.map(t=>t.gpu)),vram:q(gpu.map(t=>t.vram))}
 console.log(m,r.joint,r.series,'split',r.split,'time',r.output,r.chain,'input',r.interaction,r.delivered,'pre',r.preHit,r.preCorrect,'skew',r.skew)
 results.push(r)
}
if(process.argv.includes('--save'))fs.writeFileSync(path.join(__dirname,'data',group+'-stats.json'),JSON.stringify(results,null,2)+'\n')
