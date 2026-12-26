const fs=require("node:fs"),path=require("node:path")
function parse(text){
    const [h,...rows]=text.trim().split(/\r?\n/)
    const keys=h.split(',')
    return rows.map(s=>Object.fromEntries(s.split(',').map((v,i)=>[keys[i],Number.isFinite(+v)?+v:v])))
}
// Time uncertainty is conservative and configurable in principle. Never infer
// a physical press from a timestamp, a hit test, or a synthetic trace.
function analyze(mode,freq,start,frames,a,b,gestures){
    const scripted=mode==='synthetic'
    const result={mode,frames:frames.length,preMiss:0,postMiss:0,down:0,intercepted:0,pairs:0,
        cancelled:0,orphanUp:0,unpaired:0,exact:0,wrong:0,uncertain:0,maxError:0,wheelB:0,
        pointerA:0,pointerB:0,touchpadA:0,touchpadB:0,unknownPointer:0,
        crossings:0,unknownStarts:0,rawA:{},rawB:{},zoomA:false,panA:false,heldMotion:0,
        phases:[0,1,2].map(()=>({clickA:0,clickB:0,wheelB:0,ptpFrames:0,rawPadB:0,newInB:0,heldFromA:0})),
        physical:scripted?'NOT_TESTED':'INCOMPLETE'}
    const phase=t=>result.phases[t-start<13*freq?0:t-start<26*freq?1:2]
    let last=0,gesture=0
    const starts=new Set(),crossed=new Set()
    for(const g of gestures||[]){
        if(g.pt!==5)continue
        const id=g.down||('unknown'+g.gesture)
        const valid=g.down>0 && g.down>=start && g.down<=g.qpc && [0,1].includes(g.from)
        if(!starts.has(id)){
            starts.add(id)
            if(!valid)result.unknownStarts++
            else if(g.from===1)phase(g.down).newInB++
        }
        if(valid && g.from===0 && g.zone===1){
            if(!crossed.has(id)){result.crossings++;crossed.add(id)}
            if(g.held)phase(g.qpc).heldFromA++
        }
    }
    for(const f of frames){
        if(f.pre>0)result.preMiss++
        if(f.pre>=0&&f.post!==0)result.postMiss++
        if(f.ptp>last){
            phase(f.commit).ptpFrames+=f.ptp-last
            if(!gestures && f.gesture>gesture && f.startInB===1)phase(f.commit).newInB++
            if(!gestures && f.held && f.startInB===0)phase(f.commit).heldFromA++
            gesture=f.gesture
            if(f.held)result.heldMotion++
            if(phase(f.commit)===result.phases[0]){
                if(Math.abs(f.width-270)>4)result.zoomA=true
                if(Math.abs(f.left+Math.floor(f.width/2)-630)>3||Math.abs(f.top+Math.floor(f.height/2)-242)>3)result.panA=true
            }
            last=f.ptp
        }
    }
    function lookup(e){
        const t=e.qpc-Math.max(0,e.age)*freq/1000
        let lo=0,hi=frames.length
        while(lo<hi){const mid=(lo+hi)>>1;if(frames[mid].commit<=t)lo=mid+1;else hi=mid}
        const f=frames[lo-1],next=frames[lo]
        if(!f||e.age<0||e.age>2000)return null
        if(!scripted && (t-f.commit<=.016*freq || (next && next.begin<=e.qpc)))return null
        return f
    }
    let open=false
    for(const [zone,log] of [['A',a],['B',b]])for(const e of log){
        const p=phase(e.qpc),id=e.event
        if(id===255){
            const group=result['raw'+zone]
            group[e.raw]=(group[e.raw]||0)+1
            if(zone==='B'&&e.raw==='padHid')p.rawPadB++
        }
        if(id>=581&&id<=583){
            result['pointer'+zone]++
            if(e.pt===5)result['touchpad'+zone]++
            if(!e.pt)result.unknownPointer++
        }
        if(id===513)p['click'+zone]++
        if(zone==='A'){
            if(id===513){
                const f=lookup(e)
                if(f && e.ex>=f.left && e.ex<f.left+f.width && e.ey>=f.top && e.ey<f.top+f.height)
                    result.intercepted++
            }
            continue
        }
        if(id===522||id===526){result.wheelB++;p.wheelB++}
        if(id===513){result.down++;if(open)result.unpaired++;open=true}
        if(id===514){if(open)result.pairs++;else result.orphanUp++;open=false}
        if((id===31||id===533)&&open){open=false;result.cancelled++}
        if(id!==513 && id!==514 && !(id===512 && e.held))continue
        const f=lookup(e)
        if(!f){result.uncertain++;continue}
        const err=Math.max(Math.abs(e.lx-Math.floor((e.ex-f.left)*360/f.width)),
            Math.abs(e.ly-Math.floor((e.ey-f.top)*196/f.height)))
        result.maxError=Math.max(result.maxError,err)
        if(err===0)result.exact++;else result.wrong++
    }
    if(open)result.unpaired++
    if(!scripted){
        const [first,second,third]=result.phases
        const observed=first.clickA && result.panA && result.zoomA && second.clickB &&
            second.newInB && third.heldFromA && result.pairs && result.exact &&
            gestures && result.touchpadA && !result.unknownStarts && !result.unknownPointer
        if(result.wrong||result.postMiss||result.intercepted||result.wheelB||result.orphanUp||result.unpaired||result.cancelled)
            result.physical='REVIEW'
        else if(observed && !result.uncertain)result.physical='SCENARIO_OBSERVED'
    }
    return result
}
if(require.main===module){
    const dir=process.argv[2],read=f=>fs.readFileSync(path.join(dir,f),'utf8').trim()
    const mode=read('mode')
    if(!['physical','synthetic'].includes(mode))throw Error('bad mode')
    const frames=parse(read('frames.csv')),roles=parse(read('roles.csv'))
    if(roles.map(r=>r.role).join(',')!=='A,B,view'||new Set(roles.map(r=>r.hwnd)).size!==3||
        roles.some(r=>!Number.isSafeInteger(r.hwnd)||!r.hwnd))throw Error('bad roles')
    if(frames.some((f,i)=>f.id!==i+1||f.commit<f.begin||f.width<=0||f.height<=0||(i&&frames[i-1].commit>f.begin)))throw Error('bad frames')
    const result=analyze(mode,+read('frequency'),+read('start'),frames,parse(read('a.csv')),parse(read('b.csv')),parse(read('gestures.csv')))
    result.hitConfirmed=frames.filter(f=>f.hit===2).length
    result.hitOther=frames.filter(f=>f.hit===-1).length
    result.hitGlass=frames.filter(f=>f.hit===3).length
    result.holes=frames.filter(f=>f.hole===1).length
    result.aligned=frames.filter(f=>f.inside===1&&f.px-f.bx===Math.floor((f.px-f.left)*360/f.width)&&
        f.py-f.by===Math.floor((f.py-f.top)*196/f.height)).length
    result.adjacent=frames.filter(f=>f.next===1).length
    result.hitStatus=mode==='synthetic'&&result.hitConfirmed===0?'UNOBSERVED':'CHECK_COUNTS'
    result.guard=read('result.csv').endsWith(',true,true')
    result.ptpRegistered=read('ptp')
    result.pad=read('summary')
    result.rawRegistered=[read('rawA'),read('rawB')]
    if(mode==='physical'){
        if(!result.guard||result.ptpRegistered!=='True'||result.rawRegistered.includes('False'))result.physical='REVIEW'
    }
    fs.writeFileSync(path.join(dir,'report.json'),JSON.stringify(result,null,2)+'\n')
    console.log(JSON.stringify(result))
    if(mode==='synthetic' && (!result.guard || result.frames<5 || result.pairs!==result.frames ||
        result.exact!==3*result.frames || result.wrong || result.postMiss ||
        result.aligned!==result.frames || result.holes!==result.frames || result.hitConfirmed!==result.frames))process.exitCode=1
}
module.exports={analyze,parse}
