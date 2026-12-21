// node tools/check-m1.mjs <M1-layers 目录> <M1-full 目录>
// 独立读取所有原始步与帧，缺组、缺步、同屏不足或汇总不一致均报错。
import {readFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'
const dirs=process.argv.slice(2)
assert.equal(dirs.length,2)
const read=path=>readFileSync(path,'utf8').trim()
const rows=file=>read(file).split(/\r?\n/).slice(1).map(s=>s.split(','))
const counts=[50,200,250,300,350,500]
const values=new Map()
let steps=0,frames=0
function check(samples,column,expected,p=.95){
  const sorted=samples.map(a=>Number(a[column])).sort((a,b)=>a-b)
  assert.equal(sorted[Math.ceil(sorted.length*p)-1],Number(expected))
}
for(const [idx,dir] of dirs.entries()){
  const host=read(join(dir,'host.txt'))
  assert.match(host,/debug=False/)
  assert.match(host,/cap 0 seed 1729/)
  assert.match(host,/warmup=30 sample=60/)
  assert.match(host,idx?/1920, 1080.*vsync Disabled[\s\S]+clock=wall ticks=60/:/clock=simulation ticks=60/)
  const groups=rows(join(dir,'summary.csv'))
  assert.equal(groups.length,idx?18:72)
  for(const g of groups){
    const [round,stage,count,min,max,n,kills,hits,median,p95,contact,nav,attack,mem,fs,duration,med,frame95,fps,cpu,gpu]=g
    const key=[round,stage,count].join('-')
    assert(!values.has(key))
    assert.equal(max,count); assert.equal(min,count)
    assert(+mem>0 && +contact>0)
    const sample=rows(join(dir,key+'-steps.csv'))
    assert.equal(sample.length,+n)
    assert(sample.every(a=>a[4]===count && a[5]===count))
    assert.equal(sample.at(-1)[6],kills)
    assert.equal(sample.at(-1)[7],hits)
    check(sample,0,median,.5);check(sample,0,p95)
    check(sample,1,contact);check(sample,2,nav);check(sample,3,attack)
    if(stage==='Body'||stage==='Avoidance') assert(+kills===0 && +hits===0)
    else assert(+kills>0 && +hits>0 && +attack>0)
    if(stage==='Full'||stage==='Navigation') assert(+nav>0)
    steps+=sample.length
    if(idx){
      const frame=rows(join(dir,key+'-frames.csv'))
      assert.equal(frame.length,+fs)
      assert(Math.abs(+n-3600)<6)
      const seconds=frame.reduce((a,f)=>a+Number(f[0]),0)/1000
      assert(Math.abs(seconds-60)<.1 && Math.abs(seconds-duration)<.00001)
      assert(Math.abs(frame.length/seconds-fps)<.001)
      check(frame,0,med,.5);check(frame,0,frame95);check(frame,1,cpu);check(frame,2,gpu)
      frames+=frame.length
    }else assert.equal(sample.length,3600)
    values.set(key,{p95:+p95,frame:+frame95,fps:+fps,mem:+mem,contact:+contact,nav:+nav,cpu:+cpu,gpu:+gpu})
  }
}
const group=(count,stage)=>[1,2,3].map(r=>values.get([r,stage,count].join('-')))
const high=(g,k)=>Math.max(...g.map(r=>r[k])).toFixed(3)
const table=cols=>console.log('|'+cols.join('|')+'|')
console.log('复算通过，共 '+steps.toLocaleString('en-US')+' 个采样模拟步和 '+frames.toLocaleString('en-US')+' 个帧间隔。\n')
console.log('## 全开场景\n')
table(['同屏','第 1 轮','第 2 轮','第 3 轮','最低 FPS','碰撞','导航','渲染 CPU','渲染 GPU','工作集 MiB','各轮达标'])
table(Array(11).fill('---:'))
for(const n of counts){
  const g=group(n,'Full')
  const pass=g.every(s=>s.frame<=(n<=200?16.67:n<300?22.22:33)&&s.fps>=(n<=200?60:n<300?45:30))
  table([n,...g.map(s=>s.frame.toFixed(3)),Math.min(...g.map(s=>s.fps)).toFixed(1),
    ...['contact','nav','cpu','gpu','mem'].map(k=>high(g,k)),pass?'是':'否'])
}
console.log('\n## 低渲染开销的分层模拟\n')
table(['同屏','实体阻挡','加局部避让','加攻击','加寻路'])
table(Array(5).fill('---:'))
for(const n of counts)
  table([n,...['Body','Avoidance','Attack','Navigation'].map(stage=>high(group(n,stage),'p95'))])
