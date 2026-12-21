// 对一次独立解压包的 --smoke 输出进行复算。可选第二个参数为 --routes 输出。
import { readFileSync, readdirSync } from 'node:fs'
import { join } from 'node:path'
import assert from 'node:assert/strict'

const [, , root, csv] = process.argv
const read=file=>JSON.parse(readFileSync(join(root,file),'utf8'))
const depot=read('base/stock.json')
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
