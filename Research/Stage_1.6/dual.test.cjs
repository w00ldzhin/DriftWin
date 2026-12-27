const assert=require('node:assert/strict')
const {analyze}=require('./dual.cjs')
const setup=()=>{
 const a=[],b=[],g=[]
 for(const [i,t] of [1000,17000,30000].entries()){
  for(let j=0;j<3;j++){
   const qpc=t+5*j
   g.push({qpc,down:t,gesture:i+1,from:+(i===2),zone:+(i===2),held:+(i===2),pt:5,
     x:i===1?0:2*j,y:0,zoom:i===1?.75+.04*j:.75})
   if(i!==2)a.push({qpc,event:255,raw:'mouse'},{qpc,event:i?512:522,ex:j*5,ey:1,device:2,origin:1})
  }
 }
 b.push({qpc:29900,event:513},{qpc:30030,event:514})
 return {start:0,hz:1000,a,b,g,ok:true}
}
assert.deepEqual(analyze(setup()).observed,[true,true,true])
let x=setup();x.a=x.a.filter(r=>r.raw!=='mouse')
assert.deepEqual(analyze(x).observed,[false,false,true])
x=setup();x.a.forEach(e=>e.origin=2)
assert.deepEqual(analyze(x).observed,[false,false,true])
x=setup();x.g.at(-1).from=0;x.g.at(-2).from=0;x.g.at(-3).from=0
assert.equal(analyze(x).observed[2],false)
x=setup();x.b[0].qpc=30001
assert.equal(analyze(x).observed[2],false)
x=setup();x.b.splice(1,0,{qpc:30012,event:533})
assert.equal(analyze(x).observed[2],false)
x=setup();x.b.push({qpc:30006,event:522})
assert.equal(analyze(x).review,true)
x=setup();x.g[1].qpc=1800
assert.equal(analyze(x).observed[0],false)
x=setup();x.ok=false
assert.equal(analyze(x).review,true)
console.log('9 dual-session checks passed')
