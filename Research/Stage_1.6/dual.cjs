const fs=require('node:fs'),path=require('node:path')
const {parse}=require('../Stage_1.5.2/analyze.cjs')
function analyze({start,hz,a,b,g,ok}){
 const observed=[false,false,false]
 const phase=t=>[16,29,42].findIndex(end=>t>=start&&t-start<hz*end)
 const raw=a.filter(r=>r.event===255&&r.raw==='mouse').map(r=>r.qpc)
 const nearMouse=r=>{
   let l=0,h=raw.length
   while(l<h){const m=(l+h)>>1;if(raw[m]<r.qpc-hz*.032)l=m+1;else h=m}
   return l<raw.length&&raw[l]<=r.qpc+hz*.032
 }
 const mouse=a.filter(r=>r.device===2&&r.origin===1&&[512,522,526].includes(r.event)&&nearMouse(r))
 const groups=Object.values(Object.groupBy(g,r=>[r.gesture,r.down]))
 for(const group of groups){
   const f=group[0],p=phase(f.down),last=group.at(-1)
   if(p<0||f.from!==+(p===2)||f.down>f.qpc||group.length<2||
      group.some((r,j)=>r.pt!==5||r.from!==f.from||r.zone!==f.from||phase(r.qpc)!==p||
       (j&&(r.qpc<group[j-1].qpc||r.qpc-group[j-1].qpc>hz*.1))))continue
   const during=mouse.filter(e=>e.qpc>=f.qpc&&e.qpc<=last.qpc)
   const moved=group.some(r=>Math.hypot(r.x-f.x,r.y-f.y)>=2)
   if(p===0&&moved&&during.some(r=>r.event===522||r.event===526))observed[0]=true
   if(p===1&&group.some(r=>Math.abs(r.zoom-f.zoom)>=.02)){
      const m=during.filter(e=>e.event===512)
      if(m.some(e=>Math.hypot(e.ex-m[0].ex,e.ey-m[0].ey)>=3))observed[1]=true
   }
   if(p===2&&moved&&group.every(r=>r.held===1)){
     const edges=b.filter(e=>[513,514,515,533,31].includes(e.event))
     const prev=edges.findLast(e=>e.qpc<f.down)
     const next=edges.find(e=>e.qpc>=f.down)
     if(prev?.event===513&&phase(prev.qpc)===2&&next?.event===514&&next.qpc>=last.qpc)observed[2]=true
   }
 }
 const wheelB=b.filter(e=>e.event===522||e.event===526).length
 const unknown=groups.filter(group=>group[0].from<0).length
 return {observed,groups:groups.length,wheelB,unknown,review:!ok||!!wheelB||!!unknown||!observed.every(Boolean)}
}
module.exports={analyze}
if(require.main===module){
 const dir=process.argv[2],read=f=>fs.readFileSync(path.join(dir,f),'utf8').trim()
 if(read('mode')!=='physical'||!read('result.csv').startsWith('benchDual,'))throw Error('expected physical Dual lab')
 const result=analyze({start:+read('start'),hz:+read('frequency'),a:parse(read('a.csv')),b:parse(read('b.csv')),
   g:parse(read('gestures.csv')),ok:read('result.csv').endsWith(',true,true')&&['rawA','rawB','ptp'].every(f=>read(f)==='True')})
 fs.writeFileSync(path.join(dir,'dual.json'),JSON.stringify(result,null,2)+'\n')
 console.log(result)
}
