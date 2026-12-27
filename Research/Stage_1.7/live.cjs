const fs=require('node:fs'),path=require('node:path')
const {parse}=require('../Stage_1.5.2/analyze.cjs')
// q is the callback time in microseconds relative to this run's clock.
function match(q,e,slot,frames){
 const uncertain={status:'uncertain'}
 if(e.age<0||e.age>2000||!Number.isFinite(q))return uncertain
 const low=q-e.age*1000-16000
 let l=0,r=frames.length
 while(l<r){const m=(l+r)>>1;if(frames[m].ready<=low)l=m+1;else r=m}
 const f=frames[l-1]
 if(!f||frames[l]?.begin<=q)return uncertain
 const x=slot?f.right:f.x
 const send=status=>({status,id:f.id})
 if(!(e.x>=x&&e.x<x+f.w&&e.y>=f.y&&e.y<f.y+196*f.w/360))return send('target')
 const err=Math.max(Math.abs(e.x-e.rootX-Math.floor((e.x-x)*360/f.w)),Math.abs(e.y-e.rootY-Math.floor((e.y-f.y)*360/f.w)))
 if(err)return {...send('geometry'),err}
 if(f.seen!==f.id||f.frameRead>low||f.stamp<f.commit||f.stamp>low)return send('visualUnknown')
 return send('observed')
}
module.exports={match}
if(require.main===module){
 const read=name=>fs.readFileSync(path.join(process.argv[2],name),'utf8').trim()
 if(!/^live,.*true,true$/.test(read('result.csv')))throw Error('Expected a clean live trial')
 const [hz,zero]=read('clock').split(',').map(Number)
 const frames=parse(read('motion.csv'))
 const report={versions:frames.length,contacts:read('pad'),sources:[]}
 for(const [slot,role] of ['a','b','host'].entries()){
  const rows=parse(read('physical-'+role+'.csv'))
  const down=rows.filter(e=>[513,515].includes(e.msg))
  report.sources.push({role,down:down.length,pointerStarts:rows.filter(e=>e.msg===582&&e.pt===5).length,
   rawMouse:rows.filter(e=>e.raw==='mouse').length,rawPad:rows.filter(e=>e.raw==='padHid').length,
   wheels:rows.filter(e=>e.msg===522||e.msg===526).length,
   matches:slot===2?[]:down.map(e=>match((e.qpc-zero)*1e6/hz,e,slot,frames))})
 }
 fs.writeFileSync(path.join(process.argv[2],'live.json'),JSON.stringify(report,null,2))
 console.log(report)
}
