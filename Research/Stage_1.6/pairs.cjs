const assert=require('node:assert/strict')
const fs=require('node:fs'),path=require('node:path')
const {parse}=require('../Stage_1.5.2/analyze.cjs')
const prime=process.argv.includes('--prime')
const name=prime?'prime':'pairs'
const file=path.join(__dirname,'data/'+name+'.csv')
const quant=a=>a.length?[.5,.95,.99,1].map(q=>a.sort((a,b)=>a-b)[Math.ceil(a.length*q)-1]):[]
function grade(row){
 const {color,step}=row
 if(!color)return 'empty'
 const a=color&15,b=color>>4
 if(a<1||b<1||a>3||b>3)return 'other'
 if(b!==1+a%3)return 'mixed'
 return a===step%3+1?'current':'previous'
}
function score(rows){
 let result={steps:0,mixed:0,empty:0,other:0,current:0,previous:0,notPublished:0,final:0,strict:0,anyMixed:0}
 let elapsed=[],pub=[]
 for(const group of Object.values(Object.groupBy(rows,r=>[r.run,r.step]))){
  assert.equal(group.length,6)
  for(const [i,r] of group.entries()){
   assert.equal(r.sample,i);result[grade(r)]++
   if(r.mode&&r.commits)assert.ok(r.readyA&&r.readyB)
  }
  result.steps++
  result.anyMixed+=+group.some(r=>grade(r)==='mixed')
  const first=group.find(r=>grade(r)==='current')
  if(first)elapsed.push(first.elapsedUs)
  const committed=group.find(r=>r.commits>0)
  if(committed)pub.push(committed.commitUs)
  else result.notPublished++
  if(grade(group.findLast(r=>r.color)||{color:0})==='current')result.final++
  if(grade(group.findLast(r=>r.color&&r.ageUs>=0&&r.ageUs<=r.elapsedUs)||{color:0})==='current')result.strict++
 }
 return {...result,n:elapsed.length,firstUs:quant(elapsed),publishUs:quant(pub)}
}
assert.equal(grade({color:0x21,step:0}),'current')
assert.equal(grade({color:0x32,step:0}),'previous')
assert.equal(grade({color:0x31,step:0}),'mixed')
assert.equal(grade({color:0x55,step:0}),'other')
if(process.argv.includes('--export')){
 const base=path.resolve(__dirname,'../../target/stage16/stage15')
 const dirs=fs.readdirSync(base).filter(n=>/^Drift15-/.test(n)).map(n=>path.join(base,n))
  .filter(d=>fs.existsSync(d+'/'+name+'.csv')).sort((a,b)=>fs.statSync(a).birthtimeMs-fs.statSync(b).birthtimeMs).slice(-3)
 assert.equal(dirs.length,3)
 const data=[]
 for(const [i,d] of dirs.entries()){
  const status=fs.readFileSync(d+'/result.csv','utf8').trim()
  assert.ok(status.startsWith((prime?'benchPrime':'benchPairs')+(i+1)+',')&&status.endsWith('true,true'))
  data.push(...fs.readFileSync(d+'/'+name+'.csv','utf8').trim().split(/\r?\n/).slice(i?1:0))
 }
 fs.writeFileSync(file,data.join('\n')+'\n')
}
const rows=parse(fs.readFileSync(file,'utf8'))
for(let mode=0;mode<=(prime?2:1);mode++){
 const a=rows.filter(r=>r.mode===mode)
 assert.equal(a.length,3*18*6)
 const r=score(a)
 assert.equal(r.steps,54)
 if(prime)console.log('setupUs',a.filter(t=>!t.step&&!t.sample).map(t=>t.setupUs))
 console.log({mode,...r,series:[1,2,3].map(i=>{const x=score(a.filter(r=>r.run===i));return [x.anyMixed,x.final,x.strict]})})
}
