const assert=require('node:assert/strict')
const {score}=require('./score.cjs')
const s={id:1,begin:1,commit:2,left:20,top:30,width:180,height:98,stage:0,bx:0,by:0}
const e={qpc:50,age:0,ex:40,ey:50,lx:40,ly:40,role:2}
const grade=(changes,extra=[])=>score([s,...extra],{...e,...changes},1000)
assert.equal(grade({}).status,'exact')
assert.equal(grade({lx:42}).error,2)
assert.equal(grade({role:1}).status,'wrongWindow')
assert.equal(grade({age:3000}).status,'uncertain')
assert.equal(grade({ex:18}).status,'outside')
assert.equal(grade({},[{...s,id:2,begin:35,commit:41,left:21}]).status,'uncertain')
assert.equal(grade({},[{...s,id:2,begin:35,commit:41}]).status,'exact')
console.log('7 scoring checks passed')
