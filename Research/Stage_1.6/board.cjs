const fs=require('node:fs'),path=require('node:path')
const {parse}=require('../Stage_1.5.2/analyze.cjs')
const [dir,out]=process.argv.slice(2), read=f=>fs.readFileSync(path.join(dir,f),'utf8').trim()
const start=+read('start'),hz=+read('frequency'),guard=read('result.csv')
if(!guard.endsWith('true,true'))throw Error('guard')
const acts=parse(read('actions.csv')).map(a=>({...a,ms:Math.round((a.qpc-start)*1000/hz)}))
const frames=parse(read('board.csv'))
const quant=a=>[.5,.95,.99,1].map(q=>a.sort((a,b)=>a-b)[Math.ceil(q*a.length)-1])
const result={guard,groups:[]}
for(const mode of [0,1,2]){
 const f=frames.filter(r=>r.mode===mode)
 if(!f.length)continue
 const events=acts.filter(e=>frames.findLast(r=>r.ms<=e.ms)?.mode===mode)
 const group=Object.groupBy(events,e=>e.event)
 const counts=Object.fromEntries(Object.entries(group).map(([key,a])=>[key,a.length]))
 const detail={}
 for(const k of ['m513','m514','menu','list','click','focus','choice','select','capture','cancel','caret']){
  if(group[k])detail[k]=group[k].map(r=>r.value)
 }
 const row={mode,frames:f.length,hit:f.filter(r=>r.hit).length,capture:f.filter(r=>r.held).length,submitUs:quant(f.map(r=>r.submitUs)),counts,detail}
 if(group.slide)row.slider=quant(group.slide.map(r=>r.value))
 if(f[0].exposed!==undefined){
   row.detected=f.filter(r=>r.exposed).length
   row.remaining=f.filter(r=>r.after).length
 }
 result.groups.push(row)
 console.log(JSON.stringify(row))
}
fs.writeFileSync(out,JSON.stringify(result,null,2)+'\n')
