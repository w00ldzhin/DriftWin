const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const {parse}=require('../Stage_1.5.2/analyze.cjs')
const data=path.join(__dirname,'data')
const graph=process.argv.includes('--graph')
const name=graph?'graph':'compare'
const gname=graph?'Graph':'gpu'
if(process.argv.includes('--export')){
 const base=path.join(__dirname,'../../target/stage16/stage15')
 const latest=filter=>fs.readdirSync(base).map(n=>path.join(base,n)).filter(filter).sort((a,b)=>fs.statSync(a).birthtimeMs-fs.statSync(b).birthtimeMs)
 const load=fs.readFileSync(latest(f=>path.basename(f).startsWith(gname+'-')&&f.endsWith('.csv')).at(-1),'utf8').trim().split(/\r?\n/).map(s=>s.split(',').map(Number))
 const runs=latest(f=>fs.existsSync(f+'/'+name+'.csv')).slice(-3)
 let csv=[],gpu=['run,mode,gpu,vram']
 for(const dir of runs){
  assert.ok(fs.readFileSync(dir+'/result.csv','utf8').endsWith('true,true'))
  csv.push(...fs.readFileSync(dir+'/'+name+'.csv','utf8').trim().split(/\r?\n/).slice(csv.length?1:0))
  for(const line of fs.readFileSync(dir+'/intervals','utf8').trim().split(/\r?\n/)){
   const [run,mode,a,b]=line.split(',').map(Number)
   for(const [from,to,g,v] of load)if(from>=a&&to<=b)gpu.push([run,mode,g,v].join(','))
  }
 }
 fs.writeFileSync(data+'/'+name+'.csv',csv.join('\n')+'\n')
 fs.writeFileSync(data+'/'+(graph?'graph-load':'gpu')+'.csv',gpu.join('\n')+'\n')
}
const read=n=>parse(fs.readFileSync(data+'/'+n+'.csv','utf8'))
const quant=a=>[.5,.95,.99,1].map(q=>+a.sort((x,y)=>x-y)[Math.ceil(a.length*q)-1].toFixed(2))
const rows=read(name),load=read(graph?'graph-load':'gpu')
assert.equal(rows.length,graph?720:1080)
for(const mode of (graph?[3,4]:[0,1,2])){
 const all=rows.filter(r=>r.mode===mode),gpu=load.filter(r=>r.mode===mode)
 const steps=Object.values(Object.groupBy(all,r=>[r.run,r.step]))
 const last=steps.map(a=>a.findLast(r=>r.color>0&&r.ageUs>=0&&r.ageUs<=r.elapsedUs))
 const end=all.filter(r=>r.step===23&&r.sample===4)
 const match=r=>r&&r.color===r.expected
 const valid=r=>r.color>0&&r.ageUs>=0&&r.ageUs<=r.elapsedUs
 const first=steps.map(a=>a.find(r=>valid(r)&&match(r))).filter(Boolean)
 console.log({mode,good:last.filter(match).length,empty:last.filter(r=>!r).length,
  received:steps.filter(a=>match(a.findLast(r=>r.color>0))).length,
  noFrame:all.filter(r=>!r.color).length,future:all.filter(r=>r.color&&r.ageUs<0).length,
  old:all.filter(r=>r.color&&r.ageUs>r.elapsedUs).length,
  firstN:first.length,firstUs:quant(first.map(r=>r.elapsedUs)),
  retained:all.filter(r=>r.draw===1).length,unready:all.filter(r=>r.draw===2).length,
  phase:Array.from({length:6},(_,i)=>last.filter(r=>match(r)&&r.phase===i).length),
  api:quant(steps.map(a=>a[0].apiUs)),flush:quant(all.map(r=>r.flushUs)),
  cpu:quant(end.map(r=>r.cpuUs*100/r.blockUs)),mem:quant(end.map(r=>r.working/1048576)),
  n:gpu.length,gpu:quant(gpu.map(r=>r.gpu)),vram:quant(gpu.map(r=>r.vram)),hz:quant(end.map(r=>24e6/r.blockUs))})
}
const fixed=JSON.parse(fs.readFileSync(data+'/fixed.json','utf8'))
assert.equal(fixed.groups.length,20)
assert.ok(fixed.groups.every(g=>g.n===1&&g.ups===1&&g.role===2&&g.edges[1][6]===2&&g.raw.map(r=>r[1]).join()==='1,2'))
console.log('Fixed DOWN',Object.keys(Object.groupBy(fixed.groups,r=>r.status)),fixed.groups.filter(r=>r.status==='exact').length)
