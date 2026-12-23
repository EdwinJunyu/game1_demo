// 对一次独立解压包的 --smoke 输出进行复算。可选第二个参数为 --routes 输出。
import { existsSync, readFileSync, readdirSync } from 'node:fs'
import { join } from 'node:path'
import assert from 'node:assert/strict'

const [, , root, csv] = process.argv
const read=file=>JSON.parse(readFileSync(join(root,file),'utf8'))
// 同时支持旧版独立仓库及 M4 三槽联测，交付材料与本局带回分别计账。
const campaign=existsSync(join(root,'base/campaign-v1.json'))
  ? JSON.parse(Buffer.from(read('base/campaign-v1.json').Data,'base64').toString('utf8')) : null
const slot=campaign?.Slots[0]
const depot=slot?.Home ?? read('base/stock.json')
const runs=readdirSync(root).filter(n=>n.endsWith('.json')).map(read)
assert.deepEqual(runs.map(r=>r.Result.Result).sort(),['Abandoned','Escaped','Killed'])
assert.equal(Object.keys(depot.Settled).length,3)
const totals=[0,0,0,0,2]
const values=[1,1,8,12,3]
for(const run of runs){
  const {Manifest:m,Result:r,Bag:b}=run
  assert.ok(run.Automated && run.Economy==='E01-V1' && m.Adventure===r.Id)
  assert.equal(depot.Settled[r.Id].Score,r.Score)
  assert.ok(!m.LastAction.startsWith('自动') && !m.LastAction.startsWith('采集破坏'))
  const win=r.Result==='Escaped'
  let score=0,before=0
  m.Rows.forEach((row,i)=>{
    const kept=b.Safe[i]+(win?b.Normal[i]:i<2?Math.floor(b.Normal[i]/2):0)
    assert.equal(row.Kept,kept)
    assert.equal(row.Lost,b.Normal[i]+b.Safe[i]-kept)
    totals[i]+=kept-b.Starting[i]
    before+=(b.Normal[i]+b.Safe[i]-b.Original[i])*values[i]
    score+=Math.max(0,kept-b.Original[i])*values[i]
  })
  assert.equal(before,r.Before)
  assert.equal(score,r.Score)
  assert.deepEqual(m.Wear,Array(5).fill(win?0:10))
  if(r.Result==='Abandoned') assert.deepEqual([before,score],[20,7])
  console.log(m.Outcome,before,score,m.LastAction)
}
if(slot){
  assert.equal(campaign.Version,1)
  assert.equal(campaign.Slots.length,3)
  assert.equal(campaign.Achievements.length,3)
  const m5=slot.Delivered.length===4
  assert.deepEqual(slot.Delivered,m5?[5,0,0,10]:[5,0,0])
  assert.equal(slot.Staffed,true)
  assert.equal(slot.Pin,1)
  assert.equal(slot.Active.Kit.Hero,1)
  assert.deepEqual(slot.Heroes.map(h=>h.Expeditions),[3,0])
  const resumed=JSON.parse(Buffer.from(slot.Active.Simulation,'base64').toString('utf8'))
  assert.equal(resumed.Events.filter(e=>e.Event==='K01 投影补给').length,1)
  assert.equal(resumed.Movement.Energy,50)
  totals[0]-=m5?15:5
  console.log('Delivery, independent careers and resumed supply checked')
}
if(slot?.Delivered.length===4){
  // 直接读取引擎导出的 PCM，避免把成功注册音频节点等同于产生有效波形。
  const sounds=['stage0','stage1','stage2','stage3','stage4','street']
  const waves=[]
  for(const name of sounds){
    const wav=readFileSync(join(root,name+'.wav'))
    assert.equal(wav.toString('ascii',0,4),'RIFF')
    assert.equal(wav.readUInt32LE(24),22050)
    const pcm=wav.subarray(44)
    assert.equal(pcm.length,2*22050*(name==='street'?12:2.6))
    let peak=0,power=0
    for(let i=0;i<pcm.length;i+=2){
      const sample=pcm.readInt16LE(i)
      peak=Math.max(peak,Math.abs(sample))
      power+=sample*sample
    }
    assert.ok(peak<32767 && Math.sqrt(power*2/pcm.length)>100)
    assert.ok(!waves.some(other=>pcm.equals(other)))
    waves.push(pcm)
  }
  console.log('Five distinct chimes and street ambience checked')
}
assert.deepEqual(depot.Stock,totals)
assert.equal(depot.RepairSpent,100)
assert.equal(depot.Coins,50)
assert.deepEqual(depot.Condition,[100,100,100,100,100])
if(csv){
  const rows=readFileSync(csv,'utf8').trim().split(/\r?\n/).slice(1).map(s=>s.split(','))
  assert.equal(rows.length,20)
  assert.equal(new Set(rows.map(row=>row[0]+'-'+row[1])).size,20)
  for(const row of rows){
    assert.ok(['direct','extra30','camp','roam'].includes(row[1]))
    assert.equal(row[2],'Escaped')
    assert.equal(row[7],row[8])
    assert.ok(+row[11]>0 && +row[12]<=100)
  }
  console.log('20 route receipts checked')
}
