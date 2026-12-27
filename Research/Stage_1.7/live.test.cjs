const assert=require('node:assert/strict')
const {match}=require('./live.cjs')
const f={id:1,ready:2000,begin:1000,commit:1750,x:20,right:396,y:30,w:180,seen:1,frameRead:3000,stamp:2900}
const event={x:50,y:50,age:1,rootX:-10,rootY:10,msg:513}
const frames=[f,{...f,id:2,begin:29000,ready:34000}]
assert.equal(match(25000,event,0,frames).status,'observed')
assert.equal(match(25000,event,1,frames).status,'target')
assert.equal(match(18500,event,0,frames).status,'uncertain')
assert.equal(match(19500,event,0,frames).status,'visualUnknown')
assert.equal(match(29000,event,0,frames).status,'uncertain')
assert.equal(match(31000,event,0,frames).status,'uncertain')
assert.equal(match(25000,{...event,rootY:14},0,frames).status,'geometry')
assert.equal(match(25000,event,0,[{...f,seen:0}]).status,'visualUnknown')
assert.equal(match(25000,{...event,age:-1},0,frames).status,'uncertain')
console.log('9 physical log classification checks passed')
