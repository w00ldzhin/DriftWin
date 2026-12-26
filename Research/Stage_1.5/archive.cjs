// Export strictly numeric observations. Never copy process metadata, HWNDs or window contents.
const assert=require('node:assert/strict'),fs=require("node:fs"),path=require("node:path")
const [matrix,focus,queue,out]=process.argv.slice(2)
const lines=p=>fs.readFileSync(p,'utf8').trim().replaceAll('"','').split(/\r?\n/)
const number=x=>{assert(/^-?\d+(\.\d+)?$/.test(x));return Number(x)}
const write=(name,table)=>fs.writeFileSync(path.join(out,name+'.csv'),table.join('\n')+'\n',{flag:'wx'})
const traces=['batch,run,mode,width,fast,step,dx,pan,pre,post,placeUs,routeUs,sendUs,mask,flushUs,marker,cycleUs,elapsedUs,cpuUs,rss,leak,fixedZ,active']
const events=['run,group,id,sent,downs,moves,ups,changed,mask,focus,queued,dispatch,end,frequency']
const load=['run,cpu,gpu,vramMiB']
for(const [batch,dir,n] of [['matrix',matrix,9],['focus',focus,6],['queue',queue,3]]){
  const index=lines(path.join(dir,'index.csv')).slice(1)
  assert.equal(index.length,n)
  index.forEach((line,i)=>{
    const [mode,folder,start,stop,exit]=line.split(',')
    assert.equal(exit,'0');assert.match(folder,/^Drift15-\d+-\d+$/)
    const root=path.join(dir,'..',folder)
    assert(lines(path.join(root,'result.csv'))[0].endsWith(',true,true'))
    if(batch==='queue'){
      const freq=number(lines(path.join(root,'frequency'))[0])
      const received=lines(path.join(root,'received.csv')).map(r=>r.split(',').map(number))
      const posted=lines(path.join(root,'posted.csv')).slice(1)
      assert.equal(received.length,560);assert.equal(posted.length,560)
      const t0=received[0][1]
      posted.forEach((r,j)=>{
        const [id,g,sent,m]=r.split(',')
        assert(['burst','slowReceiver','paced','cancel','captureLoss','outBack','lastOnly'].includes(g))
        const [seq,a,b,c,d,mv,u,changed,mask,f]=received[j]
        assert.equal(number(id),seq);assert.equal(number(m),mv)
        events.push([i+1,g,seq,number(sent),d,mv,u,changed,mask,f,a-t0,b-t0,c-t0,freq].join(','))
      })
    }else{
      assert.match(mode,/^bench[ABCD]$/)
      const rows=lines(path.join(root,'bench.csv')).slice(1)
      assert.equal(rows.length,320);assert.equal(lines(path.join(root,'plan'))[0],mode+' 320')
      for(const row of rows){
        const nums=row.split(',').map(number)
        assert.equal(nums.length,20)
        traces.push([batch,i+1,mode.slice(-1),...nums].join(','))
      }
      if(batch==='focus')for(const r of lines(path.join(dir,'load.csv')).slice(1)){
        const [from,to,...values]=r.split(',')
        if(BigInt(from)>=BigInt(start)&&BigInt(to)<=BigInt(stop))load.push([i+1,...values.map(number)].join(','))
      }
    }
  })
}
fs.mkdirSync(out,{recursive:true})
write('routes',traces);write('events',events);write('load',load)
