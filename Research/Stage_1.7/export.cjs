// Copy only numeric lab traces. Drop absolute clocks, directories and HWND values.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const {parse}=require('../Stage_1.5.2/analyze.cjs')
const group=process.argv[2]
assert.ok(['base','paired'].includes(group))
const root=path.resolve(__dirname,'../../target/stage17/stage15')
const list=fs.readdirSync(root).filter(n=>n.startsWith(group+'-')&&n.endsWith('.csv.index'))
 .map(n=>path.join(root,n)).sort((a,b)=>fs.statSync(a).birthtimeMs-fs.statSync(b).birthtimeMs).at(-1)
const read=p=>fs.readFileSync(p,'utf8').trim()
const gpu=read(list.slice(0,-6)).split(/\r?\n/).map(r=>r.split(',').map(Number))
const files={trials:[],frames:[],events:[],load:[]}
const dirs=read(list).split(/\r?\n/)
assert.equal(dirs.length,group==='base'?16:12)
for(const name of dirs){
 assert.match(name,/^Drift15-\d+-\d+$/)
 const load=f=>read(path.join(root,name,f))
 const status=load('result.csv'),mode=status.split(',')[0]
 assert.match(mode,/^[ABCDE][1-4]$/);assert.ok(status.endsWith('true,true'))
 const [hz,setup,start,end]=load('clock').split(',').map(Number)
 const toUs=x=>Math.round((x-start)*1e6/hz)
 const samples=gpu.filter(([a,b])=>a>=start&&b<=end)
 for(const [a,b,util,vram] of samples)files.load.push({mode,t:toUs(a),gpu:util,vram})
 for(const [key,cols] of [['trials',['start']],['events',['send','received','ack']],['frames',[]]]){
  for(const r of parse(load(key+'.csv'))){
   assert.ok(Object.values(r).every(Number.isFinite))
   for(const col of cols)r[col]=r[col]>0?toUs(r[col]):-1
   if(key==='events'&&[123,522].includes(r.msg)){r.cx=0;r.cy=0}
   files[key].push({mode,...r,...(key==='trials'?{setup:-toUs(setup),duration:toUs(end)}:{})})
  }
 }
}
for(const [name,rows] of Object.entries(files)){
 assert.ok(rows.length)
 const out=[Object.keys(rows[0]),...rows.map(Object.values)].map(a=>a.join(',')).join('\n')+'\n'
 fs.writeFileSync(path.join(__dirname,'data',group+'-'+name+'.csv'),out)
}
