const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const events = {}, timers = new Map(), requests = []; let timerId = 0;
const progress = { dataset:{progressUrl:'/progress'}, querySelectorAll:()=>[] };
const status = { textContent:'initial' }, badge = {};
const document = {
    hidden:false, body:{classList:{remove(){}}}, addEventListener(){}, querySelectorAll:()=>[],
    querySelector: selector => selector==='[data-progress-url]' ? progress : null,
    getElementById: id => id==='poll-status' ? status : id==='album-status' ? badge : null
};
const window = { addEventListener(type,fn){ (events[type] ||= []).push(fn); } };
vm.runInNewContext(fs.readFileSync(path.join(__dirname, '../../EventPhotoFinder/wwwroot/js/tho-anh.js'),'utf8'), {
    document, window, matchMedia:()=>({addEventListener(){}}), AbortController,
    setTimeout(fn,ms){timers.set(++timerId,{fn,ms});return timerId;},clearTimeout(id){timers.delete(id);},
    fetch(url,options){return new Promise(resolve=>requests.push({options,resolve}));}
});
const emit=(type,event={})=>{for(const fn of events[type]||[])fn(event);};
const settle=async()=>{for(let i=0;i<10;i++)await Promise.resolve();};
const response=state=>({ok:true,headers:{get:()=> 'application/json'},json:async()=>state});
(async()=>{
    assert.equal(requests.length,1);
    emit('pagehide'); assert.equal(requests[0].options.signal.aborted,true);
    emit('pageshow',{persisted:true}); emit('pageshow',{persisted:true});
    assert.equal([...timers.values()].filter(t=>t.ms===1000).length,1,'restore schedules one poll');
    const [id,task]=[...timers].find(([,t])=>t.ms===1000);timers.delete(id);task.fn();
    assert.equal(requests.length,2);
    requests[0].resolve(response({})); await settle();
    assert.equal(status.textContent,'initial','abandoned result cannot change restored studio UI');
    assert.equal(requests[1].options.signal.aborted,false);
    requests[1].resolve(response({trangThai:'Sẵn sàng',mau:'success',jobs:[],anh:[],dangXuLy:false}));await settle();
    assert.equal(badge.textContent,'Sẵn sàng');assert.equal(timers.size,0);
    emit('pagehide');emit('pageshow',{persisted:true});assert.equal(timers.size,0);
    console.log('PASS: studio progress cancellation, stale responses, restore deduplication and completion');
})().catch(error=>{console.error(error);process.exitCode=1;});
