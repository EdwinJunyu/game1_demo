// 原创像素画源文件。只用 Node 内置库输出 RGBA，无外部素材或字体依赖。
import {deflateSync, crc32} from 'node:zlib'
import {writeFileSync} from 'node:fs'
let w,h,data,seed=726
const rng=n=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296*n)|0
const pick=a=>a[rng(a.length)]
function canvas(x,y){w=x;h=y;data=Buffer.alloc((w*4+1)*h)}
function u32(n){let b=Buffer.alloc(4);b.writeUInt32BE(n);return b}
function save(name){
  function chunk(type,b){let c=Buffer.concat([Buffer.from(type),b]);return Buffer.concat([u32(b.length),c,u32(crc32(c))])}
  writeFileSync('game/art/'+name+'.png',Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),
    chunk('IHDR',Buffer.concat([u32(w),u32(h),Buffer.from([8,6,0,0,0])])),chunk('IDAT',deflateSync(data)),chunk('IEND',Buffer.alloc(0))]))
}
function box(x,y,a,b,c){
  const col=parseInt(c.length===6?c+'ff':c,16)
  for(let j=Math.max(0,y|0);j<Math.min(h,y+b);j++)
    for(let i=Math.max(0,x|0);i<Math.min(w,x+a);i++)data.writeUInt32BE(col,(1+w*4)*j+1+i*4)
}
function disk(x,y,r,c){for(let i=-r;i<=r;i++){let m=Math.floor(Math.sqrt(r*r-i*i));box(x-m,y+i,m*2+1,1,c)}}
const ink='0a0c22',ice='68f7fa',gold='ffca54',pink='ff557d',white='fff7de',gray='56648a'
function sprite(rows,palette,x=0,y=0){
 rows.forEach((r,j)=>[...r].forEach((k,i)=>{if(palette[k])box(x+i,y+j,1,1,palette[k])}))
}
for(let i=0;i<3;i++){
 canvas(26,31)
 sprite([
 '          #######','        ##ccbbbbb##','       #cbbbbvvbbbb#','      #cbbvvvbbbbbbb#','      #bbvbbbbbbbbbb#',
 '     #cbbbbb#bb#bbbvb#','     #bbb#b#fb#fff#bb#','      #bb##ff#f#ff#bb#','     #bbb#fsfff#if#b#',
 '      #bb#fsfff#ff#b#','    ##b#bb#ffssff#b##','  ##rr##b#rrrrrrr##','##rrppprr#pprrrrrr#',' rr##  ##yyyyy##oy#',
 '##    #oyywyy#bbyoy#','      #yyyoy#bbyyyy#','     #wyyo##bb#o#yy#','     #yyyo#bb#yo#oo#',
 '     #bbo#bb#yyo#bb#','      ##o###yyyo###','       #oyyyyyoo#','       ##obbbbbo#','        #bb##vbb#',
 ...(i===0?['        #vb##bbb#','        #bv# #bv#','        #bb# #bb#','        #bb# #bbb#','       #ccb# #ccc#','       ##### #####']:
 i===1?['        #vb# #bb#','        #bv#  #bbb#','        #bb#   #cc#','       #bbb#    ###','       #ccb#','       #####']:
 ['       #bb#  #bb#','      #bb#   #bv#','     #cc#    #bb#','     ###     #bbb#','             #ccc#','             #####'])
 ],{'#':ink,c:ice,b:'202343',v:'393e69',f:'ffdfb2',s:'e19078',i:ice,y:gold,o:'cf672d',r:'a71c46',p:pink,w:white},0,2)
 save('runner'+i)
}
for(let n=0;n<2;n++){
 canvas(24,26)
 sprite(['      #      #','      ##   ###','     #uv###vu#','    #uvvvvvvvu#','   #uvvvvvvvvvu#','   #vbbvvbbvvvv#',
 '  #vbwwbbwwbvvu#','  #vbrrbbrrbvvu#','  #vbbbbbbbbvvu#','   #vb#rr#bvvvu#','   #vbbbbbbvvvu#',
 '  #uvvbbbbvvvbu#',' #uvv#vrvvv#vbbu#','#uvvb#vrrvv#vbbb#','#vbb##bbrvb##vbb#','#bbb#bvvbbvb#bbb#',
 '#rb##bbvbbbv##br#',' r# #bbvbbbb# #r','   #bbb#v#bbb#','   #vb# # #bb#',...(n?['   ##     #vb#','           ##']:['   #v#     ##','    ##'])],
 {'#':ink,u:'b084ed',v:'674492',b:'282041',r:pink,w:'fff0c9'},3,4)
 save('shade'+n)
}
// 同一地标三态，雨棚与屋檐独立，底板和门跨尺寸不变。
const letters={N:'1000111001101011001110001',I:'1111100100001000010011111',G:'1111110000101111000111111',H:'1000110001111111000110001',T:'1111100100001000010000100',M:'1000111011101011000110001',A:'0111010001111111000110001',R:'1111010001111101010010010',O:'0111010001100011000101110',F:'1111110000111101000010000',E:'1111110000111101000011111',C:'0111110000100001000001111'}
for(let state=0;state<3;state++){
 const light=[gray,'ffdfa0',ice][state], rim=['36456a',gold,'3977d1'][state]
 canvas(178,112)
 box(4,39,170,73,ink);box(6,41,166,67,'465079');box(9,45,160,62,'191e40')
 for(let i=0;i<10;i++){
   let x=11+i*16
   box(x,55,14,46,state?'325573':'33395c')
   if(state){
     box(x,55,14,6,light);box(x,62,14,36,state===1?'b56148':'155776')
     for(let j=0;j<3;j++){
       for(let k=0;k<4;k++)box(x+1+k*3,68+j*11+rng(3),2,5,pick([light,rim,white,'ea6880']))
       box(x,73+j*11,14,2,'182446');box(x,75+j*11,14,1,light)
     }
   }else for(let j=0;j<44;j+=4)box(x,55+j,15,1,'5b6682')
 }
 box(70,54,38,56,ink);box(72,55,34,54,light);box(74,58,30,51,state?'19293e':'465079')
 if(state){box(77,58,24,48,'100e29');box(77,100,24,6,rim);box(72,78,3,9,white)}
 else for(let j=58;j<108;j+=4)box(74,j,30,1,'222742')
 box(67,109,44,3,gray)
 for(const x of [7,156]){box(x,93,15,16,'181931');box(x,98,15,2,rim);box(x+3,96,9,1,gray)}
 save('shop'+state)
 canvas(178,112)
 box(3,8,172,46,ink);box(5,10,168,26,'373e63')
 for(let i=6;i<173;i+=6)box(i,12,2,19,'4b5580')
 for(let x of [16,43,127]){box(x,2,23,21,ink);box(x+1,3,21,16,gray);disk(x+11,11,7,'252944');disk(x+11,11,4,'414863');box(x+2,3,20,1,'9f9db7')}
 box(0,28,178,28,ink);box(1,29,176,2,light);box(2,32,174,18,'192340');box(2,50,174,3,rim)
 box(3,54,172,1,light)
 const name=['OFF','NIGHT MART','ECHO MART'][state]
 for(let i=0;i<name.length;i++)for(let j=0;j<25;j++)if(letters[name[i]]?.[j]==='1')
   box(90-name.length*6+i*12+j%5*2,36+Math.floor(j/5)*2,2,2,light)
 for(let i=0;i<3;i++)box(9+i*4,36+i*3,5,4,state===2?pink:rim)
 if(state===2){box(118,42,30,1,pink);box(147,47,26,1,ice)}
 save('roof'+state)
}
canvas(34,72);box(12,14,9,58,ink);box(14,22,2,47,gray);box(9,67,16,5,ink)
disk(16,17,16,ink);disk(16,17,14,'56648a');disk(16,17,12,'b9e7ea')
for(let i=0;i<12;i++)box(16+Math.sin(i*Math.PI/6)*10,17+Math.cos(i*Math.PI/6)*10,1,1,ink)
box(16,10,1,8,ink);box(12,17,5,2,ink);disk(16,17,1,pink);save('clock')
canvas(32,47);box(0,0,32,47,ink);box(1,1,29,44,'a13558');box(2,2,25,27,'f3daca')
for(let j=0;j<3;j++){for(let i=0;i<6;i++)box(3+i*4,4+j*9,3,5,pick([pink,'3872bc',gold]));box(2,9+j*9,25,2,'593258')}
box(4,36,17,6,ink);box(23,31,5,3,ice);save('vend')
canvas(90,89);box(39,37,9,52,ink);box(41,50,2,36,'58314e')
for(let i=0;i<40;i++){
 const x=15+rng(58),y=12+rng(38),r=7+rng(10)
 disk(x,y+5,r,ink);disk(x,y,r,'422858');disk(x-1,y-4,r-2,'743665')
 for(let j=0;j<18;j++)box(x-rng(r)+rng(r),y-rng(r),2+rng(3),2,pick(['db6785','a84a77','774074','ffafab']))
}
save('tree')
// 可重复的夜间街道路面，磨损、道线、斑马线、落樱和积水高光。
canvas(512,384);box(0,0,w,h,'1a2039')
for(let y=0;y<240;y+=12)for(let x=0;x<342;x+=24)box(x,y,23,11,pick(['272d4b','262b49','242944']))
for(let x of [0,338])box(x,0,4,244,'44496b')
for(let y of [0,240])box(0,y,342,4,'44496b')
for(let i=0;i<4000;i++)box(rng(w),rng(h),1+rng(4),1,pick(['252944','191e37','303552']))
for(let i=0;i<8;i++){box(i*44,311,22,2,'7a584f');box(426,i*31,2,14,'79504f')}
for(let i=0;i<9;i++){box(305,257+i*13,29,6,'525879');box(359+i*16,207,8,27,'494e71')}
for(let i=0;i<14;i++){let x=rng(w),y=rng(h);for(let j=0;j<28;j++)box(x+rng(38),y+rng(14),rng(25),1,pick(['232f53','2a3257','31365a']))}
for(let i=0;i<84;i++)box(rng(w),rng(h),2,1,pick(['b35b83','70436d','534265']))
save('street')
