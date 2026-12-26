const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict")
function rows(f){return fs.readFileSync(f,"utf8").trim().split(/\r?\n/).map(r=>r.split(","))}
function pct(a){a.sort((a,b)=>a-b);return [.5,.95,.99,1].map(x=>a[Math.ceil(a.length*x)-1]).join("/")}
const batch=process.argv[2],all=new Map()
for(const [mode,id,,,code] of rows(path.join(batch,"index.csv")).slice(1)){
  assert.equal(mode,'queue');assert.equal(code,'0')
  const dir=path.join(batch,'..',id)
  const f=Number(fs.readFileSync(path.join(dir,"frequency")))
  const recv=rows(path.join(dir,"received.csv")).map(r=>r.map(Number))
  const sent=rows(path.join(dir,"posted.csv")).slice(1)
  assert.equal(sent.length,560);assert.equal(recv.length,560)
  sent.forEach(([ticket,g,n,m],i)=>{
    const [seq,start,dispatch,end,d,mv,u,c,mask,focus]=recv[i]
    assert.equal(+ticket,seq)
    if(!all.has(g))all.set(g,[])
    const a=all.get(g)
    const depth=recv.slice(0,i).filter(r=>r[3]>start).length
    a.push({depth,wait:Math.round(1e6*(dispatch-start)/f),end:Math.round(1e6*(end-start)/f),sent:+n,got:d+mv+u,
      ordered:d===1&&u===1&&mv===+m&&!(mask&64),capture:!!(mask&32),click:!!(mask&16),stuck:!!(mask&128),changed:c>0,focus})
  })
}
console.log("case N sent got ordered capture click stuck changed focus / priorPending / waitUs / totalUs")
for(const [g,a] of all)console.log(g,a.length,...['sent','got','ordered','capture','click','stuck','changed','focus'].map(k=>a.reduce((n,x)=>n+Number(x[k]),0)),...['depth','wait','end'].map(k=>pct(a.map(x=>x[k]))))
