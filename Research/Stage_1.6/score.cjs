const {parse}=require('../Stage_1.5.2/analyze.cjs')
const fs=require('node:fs'),path=require('node:path')
function score(frames,e,hz){
 const t=e.qpc-e.age*hz/1000
 const f=frames.findLast(r=>r.commit<=t)
 if(!f||e.age<0||e.age>2000)return {status:'uncertain'}
 const xy=r=>[Math.floor((e.ex-r.left)*360/r.width),Math.floor((e.ey-r.top)*196/r.height)]
 const [x,y]=xy(f)
 const boundary=t-.016*hz
 const base=frames.findLast(r=>r.commit<=boundary)
 const choices=frames.filter(r=>r.begin<=e.qpc&&r.commit>boundary)
 if(base)choices.push(base)
 const errors=choices.map(r=>{const [a,b]=xy(r);return Math.max(Math.abs(e.lx-a),Math.abs(e.ly-b))})
 const inside=x>=0&&x<360&&y>=0&&y<196
 const stable=base&&choices.every(r=>xy(r).join()===[x,y].join())
 const error=Math.max(Math.abs(e.lx-x),Math.abs(e.ly-y))
 return {frame:f.id,x,y,actualX:e.lx,actualY:e.ly,role:e.role,focus:e.focus,capture:e.capture,fg:e.fg,age:e.age,
  versionAgeMs:+((t-f.commit)*1e3/hz).toFixed(2),p:[e.ex,e.ey],rect:[f.left,f.top,f.width,f.height],hwndOrigin:[e.bx,e.by],
  error:e.role===2?error:null,min:e.role===2?Math.min(...errors):null,max:e.role===2?Math.max(...errors):null,
  status:!inside?'outside':e.role!==2?'wrongWindow':!stable?'uncertain':error?'offset':'exact'}
}
module.exports={score}
if(require.main===module){
 const [dir,mode,out]=process.argv.slice(2)
 const read=f=>fs.readFileSync(path.join(dir,f),'utf8').trim()
 const hz=+read('frequency'),start=+read('start')
 const rows=parse(read('scene.csv'))
 const guard=read('result.csv')
 if(!guard.endsWith(',true,true')||!rows.length)throw Error('trace')
 const ms=q=>Math.round((q-start)*1000/hz)
 const events=['a','b'].flatMap((s,i)=>parse(read(s+'.csv')).map(e=>({...e,role:i+1,time:ms(e.qpc)}))).sort((a,b)=>a.qpc-b.qpc)
 const raw=fs.existsSync(path.join(dir,'edges.csv'))?parse('qpc,button\n'+read('edges.csv')):null
 const quant=a=>[.5,.95,.99,1].map(q=>a.sort((x,y)=>x-y)[Math.ceil(a.length*q)-1])
 const result={mode,guard,frames:rows.length,placementUs:quant(rows.map(r=>Math.round(1e6*(r.commit-r.begin)/hz))),
  eventAgeMs:quant(events.filter(e=>e.event>=512&&e.event<=526).map(e=>e.age)),
  hitB:rows.filter(r=>r.hit===2).length,groups:[]}
 for(let stage=0;stage<(mode==='pad'?3:20);stage++){
  const frames=rows.filter(r=>r.stage===stage)
  if(!frames.length){result.groups.push({stage,status:'absent'});continue}
  const list=events.filter(e=>e.qpc>=frames[0].begin&&e.qpc<(rows[frames.at(-1).id]?.begin||Infinity))
  const clicks=list.filter(e=>e.event===513)
  const totals={}
  for(const e of list){
   const key=[e.role,e.fg,e.hit,e.event,e.pt,e.device,e.event===255?e.raw:'-'].join('/')
   totals[key]=(totals[key]||0)+1
  }
  if(mode==='pad')result.groups.push({stage,totals})
  else result.groups.push({stage,n:clicks.length,ups:list.filter(e=>e.event===514).length,
    raw:raw?.filter(e=>e.qpc>=frames[0].begin&&e.qpc<(rows[frames.at(-1).id]?.begin||Infinity)).map(e=>[ms(e.qpc),e.button]),
    edges:list.filter(e=>[513,514].includes(e.event)).map(e=>[e.time,e.role,e.event,e.device,e.origin,e.focus,e.capture]),
    ...(clicks.length?{ms:clicks[0].time,...score(rows,clicks[0],hz)}:{status:'missing'})})
 }
 fs.writeFileSync(out,JSON.stringify(result,null,2)+'\n')
 console.log(mode,result.frames,result.hitB,result.placementUs,result.eventAgeMs)
 for(const r of result.groups)console.log(r.totals||[r.stage,r.n,r.ups,r.status,r.error,r.min,r.max].join(','))
}
