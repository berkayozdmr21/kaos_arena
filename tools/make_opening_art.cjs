// Generate the original vector set for the kickoff sequence. Requires @resvg/resvg-js.
const fs = require('fs'), path = require('path'), {Resvg}=require('@resvg/resvg-js');
const root = path.join(__dirname,'..','Assets','StreamingAssets','Intro');
const out = (name,w,h,shapes)=> {
  const svg='<svg xmlns="http://www.w3.org/2000/svg" width="'+w+'" height="'+h+'" viewBox="0 0 '+w+' '+h+'">'+shapes+'</svg>';
  fs.writeFileSync(path.join(root,name+'.png'),new Resvg(svg).render().asPng());
};
let seed=831;
const rand=()=>((seed=(1664525*seed+1013904223)>>>0)/4294967296);
const repeat=(n,f)=>Array.from({length:n},(_,i)=>f(i)).join('');
const group=(tr,s)=>'<g transform="'+tr+'">'+s+'</g>';
const quad=(d,c,op=1,attrs='')=>'<path fill="'+c+'" opacity="'+op+'" d="'+d+'" '+attrs+'/>';
const rect=(x,y,w,h,c,o=1)=>'<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" fill="'+c+'" opacity="'+o+'"/>';
const dot=(x,y,r,c,o=1)=>'<circle cx="'+x+'" cy="'+y+'" r="'+r+'" fill="'+c+'" opacity="'+o+'"/>';
const line=(d,c,w,o=1)=>'<path d="'+d+'" stroke="'+c+'" stroke-width="'+w+'" fill="none" opacity="'+o+'"/>';
const stops=cs=>cs.map(([n,c,a=1])=>'<stop offset="'+n+'" stop-color="'+c+'" stop-opacity="'+a+'"/>').join('');
const gradient=(id,...cs)=>'<linearGradient id="'+id+'" x1="0%" y1="0%" x2="0%" y2="100%">'+stops(cs)+'</linearGradient>';
const radial=(id,...cs)=>'<radialGradient id="'+id+'">'+stops(cs)+'</radialGradient>';
const fill=id=>'url(#'+id+')';
const defs='<defs>'+
 gradient('sky',[0,'#030d21'],[.52,'#0d2549'],[1,'#126480'])+
 gradient('field',[0,'#158982'],[.2,'#0b605d'],[1,'#06232d'])+
 gradient('beam',[0,'#cafbff',.34],[1,'#79ebf8',0])+
 radial('fog',[0,'#6df2ff',.5],[.4,'#22cbff',.22],[1,'#138bea',0])+
 radial('lamp',[0,'white'],[.08,'#ddffff',.95],[.27,'#57dcff',.48],[1,'#278cf3',0])+
 radial('vignette',[.43,'#030719',0],[1,'#010618',.78])+
 gradient('pitchLine',[0,'#d3fffb',.74],[1,'#5ce7d6',.18])+
 '</defs>';
const ice='#86eeee';
const palette=['#35e2c5','#ff714e','#ffcc41','#9f8fff'];
const lights=['#50d9ff','#65f6e3','#fff7de','#ffb477','#5fcbed','#9279fb'];
function tower(x,y,side) {
 let tr='translate('+x+' '+y+') scale('+side+' 1)';
 let grid=rect(-134,-52,268,104,'#12284a')+
 repeat(30,i=>rect(-127+i%10*26,-46+Math.floor(i/10)*32,21,25,'white',.86+.14*rand()));
 return group(tr,quad('M-32 540 L-10 0 H10 L32 540Z','#08142e')
 +repeat(9,i=>line('M-16 '+(i*43+61)+' l32 -42','#264166',5))
 +quad('M-123 -36 L120 -23 L1020 589 L145 601 Z',fill('beam'),.67)
 +quad('M-90 10 L45 -10 L537 629 L100 629 Z',fill('beam'),.55)
 +dot(0,0,490,fill('fog'))+group('rotate(-14)',grid+rect(-400,-72,800,144,fill('lamp'),.94)
 +rect(-640,-9,1280,18,fill('lamp'),.93)+rect(-260,-160,520,320,fill('fog'),.85)
 +repeat(10,i=>dot(-118+i*26,-20+rand()*40,38,fill('lamp'),.7))));
}
const curve=(x)=>(x-1200)/1200;
let stadium=defs+rect(0,0,2400,825,fill('sky'))+rect(100,115,2200,1250,fill('fog'),.85);
stadium+=repeat(420,i=>dot(rand()*2400,rand()*640,.6+rand()*1.6,ice,rand()*.4));
stadium+=quad('M0 242 Q1200 770 2400 242V860H0Z','#071731');
for (let i=0;i<3;i++) {
 let row=240+147*i, mid=770+57*i;
 let d='M0 '+row+' Q1200 '+mid+' 2400 '+row;
 stadium+=line(d,'#112944',49)+line(d,'#0f4565',6)+line('M0 '+(row+8)+' Q1200 '+(mid+8)+' 2400 '+(row+8),'#8bedff',3,.66);
 stadium+=repeat(285,k=>{
  let x=k*8.45, y=row+(mid-row)*(1-curve(x)**2)/2;
  return rect(x,y-10,4,3,'#9ddfff',.18+rand()*.76)
 });
}
stadium+=repeat(11500, i=>{
 let x=2400*rand(),min=532-254*curve(x)**2,y=min+rand()*(770-min);
 if([0,1,2].some(j=>Math.abs(y-(505+102*j-(265-45*j)*curve(x)**2))<24))return '';
 let r=.6+rand()**3*3;
 return rect(x,y,r*1.55,r,lights[i%6],.09+rand()**2*.8);
});
stadium+=repeat(40,i=>{
 let x=60*i,y=495-265*curve(x)**2;
 return line('M'+x+' '+y+' v-59','#0c1b35',4)+quad('M'+x+' '+(y-60)+' q19 -9 38 0 v21 q-19 -9 -38 0Z',palette[i%4],.65)
});
stadium+=tower(456,289,1)+tower(1944,289,-1);
stadium+=rect(0,742,2400,78,'#052233')+rect(0,748,2400,3,ice,.9);
stadium+=repeat(24,i=>group('translate('+(i*100)+' 761)',repeat(3,k=>quad('M'+k*19+' 0 h11 l-16 27 h-11Z',palette[Math.floor(i/6)],.64))));
stadium+=rect(0,799,2400,551,fill('field'))+repeat(14,i=>quad('M0 '+(800+i*i*3.5)+' h2400 v'+(i*3.5+1.4)+' H0Z','#071a37',.16));
stadium+=quad('M1176 799 H1224 L1283 1350 H1117Z',fill('pitchLine'),.75)
 +'<ellipse cx="1200" cy="1090" rx="952" ry="228" fill="none" stroke="#b1fff0" stroke-width="10" opacity=".52"/>'
 +repeat(5600,i=>{let y=rand()**.8,x=rand()*2400;return line('M'+x+' '+(804+y*552)+' l'+(4*rand()-2)+' '+(-2-y*rand()*10),i%2?'#53e1be':'#001224',1+rand()*2,.13+rand()*.18)});
stadium+=group('translate(925 607)',repeat(38,i=>line('M'+(i*14.8)+' 0v200','#97d6ed',1.6,.44))+repeat(14,i=>line('M0 '+i*15+'h550','#b6ddfc',1.4,.47))+line('M0 199 V0H550V199','#e6fcfa',9));
stadium+=rect(-260,-85,2920,1550,fill('vignette'));
out('Floodlights',2400,1350,stadium);
const glyph={
 K:'M0 0H32V42L64 0H103L60 52L100 110H59L32 67V110H0Z',
 A:'M0 110L28 0H76L104 110H69L65 90H37L32 110ZM41 67H60L51 24Z',
 O:'M0 18L19 0H82L100 18V92L82 110H18L0 92ZM34 29V81H66V29Z',
 S:'M1 18L19 0H98V27H35V39L83 48L100 63V93L82 110H0V83H66V71L18 62L1 47Z',
 R:'M0 0H81L98 16V57L81 71L103 110H65L46 75H34V110H0ZM34 25V51H65V25Z',
 E:'M0 0H95V26H34V42H86V66H34V84H95V110H0Z',
 N:'M0 0H33L69 56V0H100V110H67L31 54V110H0Z'
};
function word(str,w,y,col,side) {
 const s=w/(str.length*106-6);
 function face(color,stroke,sw,dy) {
  return group('translate('+(800-w/2)+' '+(y+dy)+') scale('+s+' 2.58)',[...str].map((c,i)=>group('translate('+(i*106)+' 0)',quad(glyph[c],color,1,'fill-rule="evenodd" stroke="'+stroke+'" stroke-linejoin="round" stroke-width="'+sw+'"'))).join(''));
 }
 return face('#020e21','#041128',10,25)+face(side,'#041128',7,14)+face(col,'#031830',3,0);
}
const logo='<defs>'+gradient('white',[0,'white'],[.61,'#f0fbff'],[1,'#a9d7ef'])+gradient('mint',[0,'#57ffe0'],[1,'#01ccaa'])+'</defs>'+
 group('translate(800 407) skewX(-12) translate(-800 -407)',word('KAOS',1070,39,fill('white'),'#7a9dbf')+word('ARENA',1284,350,fill('mint'),'#0b716c')
 +repeat(4,i=>quad('M'+(572+i*118)+' 690 h104v27h-104Z',palette[i]))
 +quad('M50 124H231V153H100ZM95 180H231V200H128ZM153 227H231V243H185Z','#0de7bf')
 +quad('M1369 124H1527L1487 153H1369ZM1369 180H1496L1463 200H1369ZM1369 227H1447L1415 243H1369Z','#0de7bf'));
out('KaosArena',1600,770,logo);
out('Glow',384,384,'<defs>'+radial('halo',[0,'white',.98],[.14,'white',.68],[.35,'white',.29],[.66,'white',.06],[1,'white',0])+'</defs>'+dot(192,192,192,fill('halo')));
