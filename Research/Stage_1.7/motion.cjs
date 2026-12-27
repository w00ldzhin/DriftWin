const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const {parse}=require('../Stage_1.5.2/analyze.cjs')
const folder=path.resolve(__dirname,'../../target/stage17/stage15')
const data=path.join(__dirname,'data')
function stats(a){return [.5,.95,.99,1].map(p=>a.sort((a,b)=>a-b)[Math.ceil(a.length*p)-1])}
function exportMotion(){
 const rows=[]
 for(const mode of ['motion','fenced','joined','paced']){
  const runs=fs.readdirSync(folder).filter(f=>/^Drift15-/.test(f)).map(f=>path.join(folder,f)).filter(d=>
   fs.existsSync(d+'/motion.csv')&&fs.readFileSync(d+'/motion.csv','utf8').includes('seen')&&
   fs.readFileSync(d+'/result.csv','utf8').startsWith(mode+',')).sort((a,b)=>fs.statSync(a).birthtimeMs-fs.statSync(b).birthtimeMs).slice(-3)
  assert.equal(runs.length,3)
  for(const [i,dir] of runs.entries()){
   const read=name=>fs.readFileSync(dir+'/'+name,'utf8').trim()
   assert.ok(read('result.csv').endsWith('true,true'))
   const [hz,start]=read('clock').split(',').map(Number),us=t=>Math.round((t-start)*1e6/hz)
   const a=parse(read('motion.csv')),e=parse(read('events.csv'))
   assert.equal(a.length,144)
   for(const f of a){
    const msg=e.find(t=>t.id===f.id)
    rows.push({mode,run:i+1,...f,displayed:f.displayed??-1,vblank:f.vblank??-1,eligible:f.eligible??-1,
       msg:msg?.msg||0,send:msg?us(msg.send):-1,receive:msg?us(msg.received):-1,version:msg?.version||0})
   }
  }
 }
 fs.writeFileSync(data+'/motion.csv',[Object.keys(rows[0]),...rows.map(Object.values)].map(r=>r.join(',')).join('\n')+'\n')
}
if(process.argv.includes('--export'))exportMotion()
const all=parse(fs.readFileSync(data+'/motion.csv','utf8'))
for(const m of ['motion','fenced','joined','paced']){
 const rows=all.filter(t=>t.mode===m),n=test=>rows.filter(test).length
 assert.equal(rows.length,432)
 const bound=r=>r.version===r.id&&r.ready<=r.send&&r.send<=r.receive
 const both=r=>bound(r)&&r.id===r.seen&&r.color===r.want&&r.hit+(r.held===r.slot?1:0)>0&&!r.err
 const strict=r=>both(r)&&r.commit<=r.stamp&&r.stamp<=r.frameRead&&r.frameRead<=r.send
 const atSend=r=>both(r)&&r.commit<=r.stamp&&r.stamp<=r.send
 const displayed=r=>atSend(r)&&r.displayed>=r.stamp&&r.displayed<=r.eligible&&r.eligible<=r.send
 let span=0,open=0,validated=0
 for(const run of [1,2,3]){
  const block=rows.filter(r=>r.run===run)
  assert.equal(block.length,144)
  for(const [j,r] of block.entries()){
   assert.equal(r.id,j+1)
   if(j&&r.receive>=0)assert.ok(r.begin>=block[j-1].receive)
   assert.ok(r.begin<=r.commit&&r.commit<=r.ready&&r.ready<=r.frameRead)
   const end=block[j+1]?.begin??r.receive
   span+=end-r.begin
   if(both(r)&&r.commit<=r.stamp)open+=Math.max(0,end-Math.max(r.frameRead,r.stamp))
   if(displayed(r))validated+=Math.max(0,end-r.eligible)
  }
 }
 console.log(m,{edges:n(r=>r.msg===513&&r.hit&&r.after),released:n(r=>r.msg===514&&!r.after&&r.selection>0),
    atSend:n(atSend),displayed:n(displayed),dispDown:n(r=>r.msg===513&&displayed(r)),
    blank:n(r=>atSend(r)&&r.vblank>=r.stamp&&r.vblank<=r.eligible),eligible:n(r=>r.eligible>=r.stamp&&r.stamp>0),
    occupancy:[open/span,validated/span].map(v=>+(100*v).toFixed(2)),
    prep:stats(rows.filter(r=>r.msg===513).map(r=>r.commit-r.begin)),interaction:stats(rows.map(r=>r.receive-r.begin)),
    captured:n(r=>r.msg===512&&r.held===r.slot&&r.after),focus:n(r=>r.focus),error:n(r=>r.err!==0),
    bound:n(bound),noSample:n(r=>!r.color),seen:n(r=>r.seen===r.id),current:n(r=>r.want===r.color),
    joint:n(both),strict:n(strict),jointDown:n(r=>r.msg===513&&both(r)),strictDown:n(r=>r.msg===513&&strict(r)),
    future:n(r=>r.stamp>r.frameRead),old:n(r=>r.seen>0&&r.seen<r.id),
    runs:[1,2,3].map(i=>n(r=>r.run===i&&both(r))),wait:stats(rows.map(r=>r.frameRead-r.commit)),
    hz:rows.filter(t=>t.id===144).map(t=>+(144e6/t.receive).toFixed(2))})
}
