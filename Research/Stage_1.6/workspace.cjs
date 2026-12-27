const assert=require('node:assert/strict')
const fs=require('node:fs'), path=require('node:path')
const {parse}=require('../Stage_1.5.2/analyze.cjs')
function score(rows){
 assert.equal(rows.length,42*5)
 const result={hits:0,selected:0,focus:0,capture:0,free:0,menu:0,cancel:0,expected:0,fresh:0,missing:0,stale:0,visible:[0,0,0]}
 for(let i=0;i<42;i++){
  let a=rows.slice(i*5,i*5+5)
  const gen=i<18?1:i<21?0:2
  for(const [s,r] of a.entries()){
   assert.equal(r.step,i);assert.equal(r.sample,s);assert.equal(r.generation,gen)
   const base=2+i%2, peer=gen?(i%2?2:1):5
   assert.equal(r.want,base+16*peer+256*(gen?peer:base))
  }
  const last=a.findLast(r=>r.color!==0),end=a.at(-1)
  if(!last)result.missing++
  else if(last.want===last.color){result.expected++;result.visible[gen]++}
  else result.stale++
  const timed=a.findLast(r=>r.color&&r.ageUs>=0&&r.ageUs<=r.elapsedUs)
  if(timed&&timed.color===timed.want)result.fresh++
  for(const name of ['hits','selected','focus','capture','free','menu','cancel'])result[name]+=end[name]
 }
 return result
}
module.exports={score}
if(require.main===module){
 const data=path.join(__dirname,'data/workspace.csv')
 if(process.argv.includes('--export')){
  const base=path.resolve(__dirname,'../../target/stage16/stage15')
  const runs=fs.readdirSync(base).filter(f=>/^Drift15-/.test(f)).map(f=>path.join(base,f))
   .filter(f=>fs.existsSync(f+'/workspace.csv')).sort((a,b)=>fs.statSync(a).birthtimeMs-fs.statSync(b).birthtimeMs).slice(-3)
  assert.equal(runs.length,3)
  const output=[]
  for(const [i,f] of runs.entries()){
   const result=fs.readFileSync(f+'/result.csv','utf8').trim()
   assert.ok(result.startsWith('benchWorkspace'+(i+1)+',')&&result.endsWith('true,true'))
   const raw=fs.readFileSync(f+'/workspace.csv','utf8').trim()
   score(parse(raw))
   output.push(...raw.split(/\r?\n/).slice(i?1:0))
  }
  fs.writeFileSync(data,output.join('\n')+'\n')
 }
 const rows=parse(fs.readFileSync(data,'utf8'))
 for(let run=1;run<=3;run++)console.log(run,score(rows.filter(r=>r.run===run)))
}
