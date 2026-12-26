const fs=require('node:fs'),path=require('node:path')
const {parse}=require('../Stage_1.5.2/analyze.cjs')
function predict(prev,last,dt,gain){
 if(!prev||prev.t>=last.t||prev.stage!==last.stage)return last.q
 return Math.round(last.q+(last.q-prev.q)*gain*dt/(last.t-prev.t))
}
module.exports={predict}
if(require.main===module){
 const dir=path.join(__dirname,'data')
 const clicks=JSON.parse(fs.readFileSync(dir+'/fixed.json','utf8')).groups
 const trace=dir+'/trajectory.csv'
 if(process.argv[2]){
    const read=f=>fs.readFileSync(path.join(process.argv[2],f),'utf8').trim()
    const hz=+read('frequency'),start=+read('start')
    const rows=parse(read('scene.csv')).filter(f=>f.stage>=0)
    fs.writeFileSync(trace,['id,t,stage,left,top,width,height',...rows.map(f=>[f.id,Math.round(1e6*(f.commit-start)/hz),f.stage,f.left,f.top,f.width,f.height].join(','))].join('\n')+'\n')
 }
 const frames=parse(fs.readFileSync(trace,'utf8'))
 const summary=[]
 for(const lag of [0,4,8,16,32]){
  const tests=[]
  for(const click of clicks){
    const [x,y]=click.p
    const series=frames.filter(f=>f.stage===click.stage)
    for(const [i,f] of series.entries()){
     if(i<6)continue
     const at=f.t-lag*1000
     const j=series.findLastIndex(g=>g.t<=at)
     if(j<2)throw Error('insufficient history')
     const cell=g=>Math.floor((x-g.left)*360/g.width)
     const q=g=>Math.floor((y-g.top)*196/g.height)
     const error=gain=>Math.max(...[cell,q].map(fn=>{
       const wrap=g=>({...g,q:fn(g)})
       return Math.abs(fn(f)-predict(wrap(series[j-2]),wrap(series[j]),f.t-series[j].t,gain))
     }))
     tests.push({stage:f.stage,hold:error(0),half:error(.5),linear:error(1)})
    }
  }
  for(const method of ['hold','half','linear'])for(const phase of [-1,0,1,2,3,4]){
    const a=tests.filter(r=>phase<0||r.stage%5===phase).map(r=>r[method]).sort((a,b)=>a-b)
    const q=p=>a[Math.ceil(p*a.length)-1]
    const row={lag,method,phase,n:a.length,exact:a.filter(x=>x===0).length,p50:q(.5),p95:q(.95),p99:q(.99),max:q(1)}
    if(phase===-1)console.log(Object.values(row).join(' '))
    summary.push(row)
  }
 }
 fs.writeFileSync(dir+'/prediction.csv',[Object.keys(summary[0]).join(','),...summary.map(r=>Object.values(r).join(','))].join('\n')+'\n')
}
