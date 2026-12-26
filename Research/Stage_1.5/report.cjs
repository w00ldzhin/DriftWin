// node report.cjs <absolute or relative batch directory>
const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict")
const batch=process.argv[2]
const read=f=>fs.readFileSync(f,"utf8").trim()
function csv(file) {
  const [header,...data]=read(file).replaceAll('"','').split(/\r?\n/)
  const keys=header.split(',')
  return data.map(row=>Object.fromEntries(row.split(',').map((x,i)=>[keys[i],x!==''&&Number.isFinite(+x)?+x:x])))
}
const index=csv(path.join(batch,"index.csv"))
assert.deepEqual(index.map(i=>i.case),read(path.join(batch,"plan")).split(/\r?\n/))
const load=path.join(batch,"load.csv")
const samples=fs.existsSync(load)?csv(load):[]
function pct(v){
  const t=v.filter(Number.isFinite).sort((a,b)=>a-b)
  if(!t.length)return "-"
  return [.5,.95,.99,1].map(p=>t[Math.ceil(p*t.length)-1]).join('/')
}
const count=(a,f)=>a.filter(f).length
const groups=new Map()
for(const r of index){
  assert.equal(r.exit,0)
  assert.match(r.folder,/^Drift15-\d+-\d+$/)
  const dir=path.join(batch,"..",r.folder)
  const rows=csv(path.join(dir,"bench.csv"))
  const [mode,n]=read(path.join(dir,'plan')).split(" ")
  assert.equal(mode,r.case);assert.equal(rows.length,+n)
  assert.equal(new Set(rows.map(x=>[x.width,x.fast,x.step].join())).size,+n)
  const last=rows.at(-1)
  const key=mode.slice(5)
  if(!groups.has(key))groups.set(key,[])
  groups.get(key).push(...rows)
  const sys=samples.filter(x=>x.from>=r.from&&x.until<=r.until)
  console.log(key,'n',n,'CPU%',(100*last.cpuUs/last.elapsedUs).toFixed(1),'Hz',(1e6*n/last.elapsedUs).toFixed(1),
    'RSSMiB',(Math.max(...rows.map(x=>x.rss))/1048576).toFixed(1),'p50us',pct(rows.map(x=>x.placeUs)).split('/')[0],
    'ok',count(rows,x=>x.mask===59&&x.fixedZ===1&&x.post===0),'load',sys.length,...['cpu','maxEngine','maxDwmTrial','dedicatedDwmTrial'].map(k=>pct(sys.map(x=>x[k]))))
}
for(const [k,a] of groups){
  const num=f=>count(a,f)
  console.log(k,'N',a.length,'sent triples',num(x=>x.sendUs>0),'D/M/U/cap/click/orderErr/stuck',...[1,8,2,32,16,64,128].map(b=>num(x=>x.mask&b)),
     'exact',num(x=>x.post===0),'raised',num(x=>x.leak),'outside ok',num(x=>x.fixedZ),'marker 1/0/NA',...[1,0,-1].map(m=>num(x=>x.marker===m)))
  for(const field of ['placeUs','routeUs','sendUs','flushUs','cycleUs'])console.log(field,pct(a.map(r=>r[field]).filter(x=>x>=0)))
  for(const t of [0,1]){
    const g=a.filter(r=>r.fast===t)
    const b=g.filter(r=>r.step>0)
    console.log('fast',t,'loop',pct(g.map(r=>r.cycleUs)),'first/total',g.length-b.length,g.length,'continuing N/hit/exact/<=1/error',b.length,count(b,x=>x.pre>=0),count(b,x=>x.pre===0),count(b,x=>x.pre>=0&&x.pre<=1),pct(b.map(x=>x.pre).filter(x=>x>=0)))
    console.log('width: maxError/hits',...[...new Set(b.map(x=>x.width))].map(w=>{
      const h=b.filter(x=>x.width===w&&x.pre>=0)
      return w+':'+(h.length?Math.max(...h.map(x=>x.pre)):'-')+'/'+h.length
    }))
  }
}
