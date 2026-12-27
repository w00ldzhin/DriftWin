const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const {parse}=require('../Stage_1.5.2/analyze.cjs')
const root=path.resolve(__dirname,'../../target/stage17/stage15')
const file=name=>path.join(__dirname,'data/race-'+name+'.csv')
if(process.argv.includes('--export')){
 const data={steps:[],rays:[]}
 for(const mode of ['early','follow']){
  const dirs=fs.readdirSync(root).filter(n=>/^Drift15-/.test(n)).map(n=>path.join(root,n))
    .filter(d=>fs.existsSync(d+'/rays.csv')&&fs.readFileSync(d+'/result.csv','utf8').startsWith(mode+','))
    .sort((a,b)=>fs.statSync(a).birthtimeMs-fs.statSync(b).birthtimeMs).slice(-3)
  assert.equal(dirs.length,3)
  for(const [i,d] of dirs.entries()){
   assert.ok(fs.readFileSync(d+'/result.csv','utf8').trim().endsWith('true,true'))
   for(const n of Object.keys(data)){
    const a=parse(fs.readFileSync(d+'/'+n+'.csv','utf8'))
    if(n==='steps')assert.equal(a.length,180)
    data[n].push(...a.map(r=>({mode,run:i+1,...r})))
   }
  }
 }
 for(const [name,rows] of Object.entries(data))fs.writeFileSync(file(name),[Object.keys(rows[0]),...rows.map(Object.values)].map(a=>a.join(',')).join('\n')+'\n')
}
const read=name=>parse(fs.readFileSync(file(name),'utf8'))
const rays=read('rays'),steps=read('steps')
const q=a=>[.5,.95,.99,1].map(p=>a.sort((a,b)=>a-b)[Math.ceil(p*a.length)-1])
for(const mode of ['early','follow']){
 const measurements=[]
 for(const run of [1,2,3]){
  const subset=a=>a.filter(x=>x.mode===mode&&x.run===run)
  const points=subset(rays),frames=subset(steps)
  assert.equal(frames.length,180)
  for(const [j,f] of frames.entries()){
   assert.ok(f.id===j+1&&f.seen<=f.id&&f.read>=f.commit)
   assert.equal(f.cx,Math.floor((300-f.x)*360/f.w))
   assert.equal(f.cy,Math.floor((264-f.y)*360/f.w))
  }
  for(const p of points){
   const current=frames.findLast(r=>r.commit<=p.t)
   const observed=frames.findLast(r=>r.seen>0&&r.read<=p.t)
   const known=frames.findLast(r=>r.seen>0&&r.read<=p.t&&r.stamp>=0&&r.stamp<=p.t)
   const delta=f=>f&&p.hit&&p.stable?Math.max(Math.abs(f.cx-p.cx),Math.abs(f.cy-p.cy)):null
   const image=delta(frames[observed?.seen-1]),latest=delta(current)
   const timestamp=delta(frames[known?.seen-1])
   measurements.push({run,image,latest,timestamp,hit:p.hit,stable:p.stable})
  }
 }
 const n=f=>measurements.filter(f).length
 console.log(mode,{n:measurements.length,hit:n(t=>t.hit),unstable:n(t=>!t.stable),
  latest:n(t=>t.latest===0),image:n(t=>t.image===0),timestamp:n(t=>t.timestamp===0),
  both:n(t=>t.image===0&&t.latest===0),unresolved:n(t=>t.image===null),error:q(measurements.map(t=>t.image).filter(x=>x!==null)),
  perRun:[1,2,3].map(i=>[n(t=>t.run===i&&t.image===0),n(t=>t.run===i)])})
}
