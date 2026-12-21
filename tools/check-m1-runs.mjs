// 复核一次全新解压运行的 JSON。缺失记录、重复设备、输入丢失、漏记伤害均会失败。
import assert from 'node:assert/strict'
import {readFileSync, readdirSync} from 'node:fs'
import {join} from 'node:path'

const dir=process.argv[2] ?? 'docs/M1/data'
function logs(folder){
  return readdirSync(folder).filter(f=>f.endsWith('.json'))
    .map(file=>JSON.parse(readFileSync(join(folder,file),'utf8')))
}
const runs=logs(dir)
assert.deepEqual(runs.map(r=>r.Result.Result).sort(),['Abandoned','Escaped','Killed'])
for(const r of runs){
  assert.ok(r.Automated && r.Cap===500 && r.TickRate===60)
  const {Result,Before,Kills,Score,Tick,DamageTaken}=r.Result
  assert.equal(Kills,Before)
  assert.ok(Before>0)
  assert.equal(Score,Result==='Escaped'?Before:0)
  assert.equal(r.Events.at(-1).Event,Result)
  assert.equal(r.Events.at(-1).Tick,Tick)
  assert.equal(r.Events.filter(e=>e.Event==='影怪命中').length*10,DamageTaken)
  if(Result==='Escaped'){
    assert.ok(r.FirstBored && r.FirstExitIntent)
    assert.ok(r.Events.some(e=>e.Event.endsWith(' 锁定')))
  }
  console.log(Result,{Before,Score,Tick,DamageTaken})
}
const devices=[]
for(const log of logs(join(dir,'drills'))){
  assert.ok(log.Automated && log.PerfectCount===10 && log.CrossCount===10)
  assert.equal(log.Trials.length,11)
  const pad=log.Trials[0].PadTicks>0
  devices.push(pad?'pad':'keys')
  log.Trials.forEach((t,i)=>{
    assert.equal(t.Trial,i)
    assert.equal(t.Scenario,i===0?'无攻击':i<8?'预警':'低体力')
    assert.equal(t.PadTicks,pad?168:0)
    assert.equal(t.KeyboardTicks,pad?0:168)
    assert.equal(t.Events[0].Stamina,i>=8?30:100)
    assert.equal(t.Events[0].Nearby,8)
    assert.ok(t.Events.every(e=>e.Device===(pad?'手柄':'键鼠')))
    for(const k of ['DeviceSwitches','InvalidAimTicks','PlayerOffscreenTicks','Damage','Rejected'])
      assert.equal(t[k],0,k)
    assert.equal(t.BlockedTicks,t.LongestBlock)
    assert.ok(t.BlockedTicks>0)
    assert.deepEqual([t.Attempts,t.Dodges,t.Crossed,t.Perfects],[1,1,1,i===0?0:1])
    assert.equal(t.Events.find(e=>e.Event==='起闪').Tick,101)
    assert.equal(t.Events.filter(e=>e.Event==='完美闪避').length,t.Perfects)
  })
  console.log(devices.at(-1),'11 trials, blocked ticks',log.Trials.map(t=>t.BlockedTicks).join(','))
}
assert.deepEqual(devices.sort(),['keys','pad'])
