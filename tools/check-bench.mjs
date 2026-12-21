// 独立复算原始采样文件，拒绝把 quick 模式或缺轮次的数据算作正式结果。
import {readFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'
const dir=process.argv[2]
const read=file=>readFileSync(join(dir,file),'utf8').trim()
const meta=read('host.txt')
assert.match(meta,/debug=False/)
assert.match(meta,/1920, 1080.*vsync Disabled cap 0/)
assert.match(meta,/warmup 30s sample 60s/)
const records=new Map()
for(const line of read('summary.csv').split(/\r?\n/).slice(1)){
  const [round,light,num,frames,seconds,median,p95,fps,memory,cpu,gpu,budget]=line.split(',')
  const key=[round,light,num].join('-')
  const raw=read(key+'.csv').split(/\r?\n/).slice(1).map(r=>r.split(',').map(Number))
  assert.equal(raw.length,+frames)
  assert.ok(Math.abs(+seconds-60)<.15)
  assert.ok(!records.has(key))
  const sorted=i=>raw.map(r=>r[i]).sort((x,y)=>x-y)
  const times=sorted(0)
  const percentile=(data,p)=>data[Math.ceil(p*data.length)-1]
  assert.equal(+median,percentile(times,.5))
  assert.equal(+p95,percentile(times,.95))
  assert.equal(+cpu,percentile(sorted(1),.95))
  assert.equal(+gpu,percentile(sorted(2),.95))
  assert.ok(Math.abs(1000*raw.length/times.reduce((a,b)=>a+b,0)-fps)<.01)
  assert.equal(+budget,num<=200?16.67:num<300?22.22:33)
  records.set(key,{p95:+p95,fps:+fps,memory:+memory,ok:+p95<=+budget&&+fps>=(num<=200?60:num<300?45:30)})
}
assert.equal(records.size,36)
console.log('|光影与淡化|同屏|第一轮 P95|第二轮 P95|第三轮 P95|最低 FPS|最高采样内存 MiB|三轮都达预算|')
console.log('|---|---:|---:|---:|---:|---:|---:|---|')
for(const light of ['on','off'])for(const count of [50,200,250,300,350,500]){
  const runs=[1,2,3].map(r=>records.get([r,light,count].join('-')))
  console.log('|'+[light,count,...runs.map(r=>r.p95.toFixed(3)),Math.min(...runs.map(r=>r.fps)),Math.max(...runs.map(r=>r.memory)),runs.every(r=>r.ok)?'是':'否'].join('|')+'|')
}
