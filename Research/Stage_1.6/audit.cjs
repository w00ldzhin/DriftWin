const fs=require('node:fs')
const {parse}=require('../Stage_1.5.2/analyze.cjs')
const rows=parse(fs.readFileSync(__dirname+'/../Stage_1.5.2/data/layers.csv','utf8'))
const groups=Object.groupBy(rows,r=>[r.run,r.group,r.step,r.slot])
let study=[]
for(const n of [1,4])for(const bridge of [0,1])for(const tol of [0,1000,5000,Infinity]){
 const sample=Object.values(groups).filter(a=>a[0].n===n&&a[0].bridge===bridge)
 const summary={n,bridge,tol:Number.isFinite(tol)?tol:'noLowerBound',steps:sample.length,correct:0,noFrame:0,closed:0,closedCorrect:0}
 for(const a of sample){
  const last=a.findLast(r=>r.color>=0&&r.captureAgeUs<=r.elapsedUs&&r.captureAgeUs>=-tol)
  const correct=last?.color===a[0].want
  summary.correct+=+correct
  summary.noFrame+=+(!last)
  if(a[0].phase==='dismiss'&&a[0].slot===0){
   summary.closed++
   summary.closedCorrect+=+correct
  }
 }
 study.push(summary)
}
console.table(study)
const exception=groups['2,0,21,0']
if(!exception||exception.at(1).color!==2)throw Error('source mismatch')
fs.writeFileSync(__dirname+'/data/sensitivity.json',JSON.stringify({study,exception},null,2)+'\n')
