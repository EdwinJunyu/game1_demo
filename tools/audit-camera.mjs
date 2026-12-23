// 检查原始 30 fps 录像，按模拟轨迹预测锚点并在实帧中寻找关键像素。
// 不依赖窗口位置或编辑器截图。彩色标记缺失会计入 missing，不能当成通过。
import {spawn} from 'node:child_process'
import {createWriteStream} from 'node:fs'
const [, , ffmpeg, source, output] = process.argv
const w=1920,h=500, size=w*h*3
const child=spawn(ffmpeg,['-loglevel','error','-threads','2','-i',source,'-vf','crop=1920:500:0:100','-f','rawvideo','-pix_fmt','rgb24','pipe:1'],{stdio:['ignore','pipe','inherit']})
const csv=createWriteStream(output)
csv.write('part,frame,zoom,sign_x,clock_x,jacket_y,screen_dx\n')
const frame=Buffer.alloc(size)
let filled=0,n=0,last,previousClock,lastFrame,duplicate=false
const rows=Array.from({length:8},()=>({visible:0,missing:0,reverse:0,clockFound:0,clockReverse:0,jacketFound:0}))
function check(){
  // 部分引擎版本在退出时再写一次末帧。仅在像素完全一致时允许这一帧。
  if(n===1928 && !duplicate && frame.equals(lastFrame)){ duplicate=true; return }
  if(n===1927) lastFrame=Buffer.from(frame)
  let part=Math.floor(n/241), k=n%241
  const stats=rows[part]
  const z=[.8,1,1.2,1-.2*Math.cos(k*Math.PI/120)][part%4], scale=z*3
  const cx=960-Math.round((-500+1000*(1-Math.abs(k-120)/120)*1)*scale)
  // 延伸至两边的高饱和青色顶灯带。只统计边缘位于视窗内的帧。
  let expected=cx-88*scale, sign='', clock='',jacket='',dx=''
  if(expected>15 && expected<1870){
    stats.visible++
    const y=Math.round(440-65*scale)
    outer: for(let x=Math.round(expected)-10;x<expected+11;x++){
      for(let j=y-3;j<=y+4;j++){
        let d=(j*w+x)*3, r=frame[d],g=frame[d+1],b=frame[d+2]
        if(g>65 && b>80 && g-r>28 && b-r>33){sign=x;break outer}
      }
    }
    if(sign==='') stats.missing++
    if(sign!=='' && last!=='' && last!=null && k>0){
      dx=sign-last
      if(k<=120? dx>0: dx<0)stats.reverse++
    }
  }
  last=sign
  let x0=cx-126*scale
  if(x0>48&&x0<w-48){
    const y=Math.round(440-23*scale)
    // 只看左缘。淡化时钟面比人物面部更暗，宽窗口会误把人脸当站钟。
    for(let x=Math.round(x0-14*scale);x<x0-8*scale;x++){
      let d=(y*w+x)*3
      if(frame[d]>78 && frame[d+1]>91 && frame[d+2]>108){clock=x;stats.clockFound++;break}
    }
  }
  if(clock!=='' && previousClock!=='' && previousClock!=null && k>0 &&
      (k<=120 ? clock>previousClock : clock<previousClock)) stats.clockReverse++
  previousClock=clock
  for(let y=436;y>440-20*scale && jacket==='';y--){
    for(let x=943;x<=977;x++){
      let d=(y*w+x)*3
      if(frame[d]>165 && frame[d+1]>128 && frame[d+2]<135){jacket=y+100;stats.jacketFound++;break}
    }
  }
  csv.write([part,k,z.toFixed(4),sign,clock,jacket,dx].join(',')+'\n')
  n++
}
for await(const chunk of child.stdout){
  for(let i=0;i<chunk.length;){
    const length=Math.min(size-filled,chunk.length-i)
    chunk.copy(frame,filled,i,i+length)
    filled+=length;i+=length
    if(filled===size){check();filled=0}
  }
}
csv.end()
console.table(rows)
console.log({frames:n,duplicate})
if(n!==1928||filled) throw new Error('unexpected frame count '+n)
