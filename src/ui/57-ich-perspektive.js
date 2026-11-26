/* ====== Ich-Perspektive: das Werk zu Fuß spielen ======
   Taste P schaltet um. Maus: umsehen (der Zeiger wird gefangen), W A S D: laufen, Umschalt: rennen, Leertaste: springen.
   Gebaut und ausgewählt wird mit dem Fadenkreuz in der Bildmitte, genau wie sonst mit der Maus: Linksklick baut oder wählt aus,
   Rechtsklick legt das Werkzeug weg, R dreht, Zahlentasten wählen aus der Leiste.
   Alt oder ein geöffnetes Fenster geben den Mauszeiger frei; ein Klick ins Bild fängt ihn wieder.
   Maßstab: ein Feld ≈ zwei Meter, Augenhöhe 1,7 m. */
const ICH={an:false,x:0,z:0,y:0,yS:0,vy:0,yaw:0,pitch:0,tasten:{},alt:null,AUGE:.82,boden:true,R:.2};
const ICH_FREI={strasse:1,gleis:1};
const ichGefangen=()=>document.pointerLockElement===canvas;
function ichBegehbar(x,z){const i=Math.floor(z)*N+Math.floor(x);if(x<1||z<1||x>=N-1||z>=N-1||TER[i]<1)return false;const e=at(Math.floor(x),Math.floor(z));return!e||isBelt(e)||!!ICH_FREI[e.k]}
function ichBoden(x,z){return YL(Lv(Math.floor(x),Math.floor(z)))}
function ichFangen(){if(ichGefangen())return;try{const p=canvas.requestPointerLock({unadjustedMovement:true});if(p&&p.catch)p.catch(()=>{try{canvas.requestPointerLock()}catch(e){}})}catch(e){try{canvas.requestPointerLock()}catch(e2){}}}
function ichAn(){if(ICH.an||!G||SHELL.titel)return;ICH.an=true;
 // Startpunkt: Mitte des Bildschirms, auf das nächste freie Feld gesetzt
 let x=C.x,z=C.z;for(let r=0;r<30&&!ichBegehbar(x,z);r++){let f=false;for(let a=0;a<16&&!f;a++){const q=a/16*6.283,nx=C.x+Math.cos(q)*r,nz=C.z+Math.sin(q)*r;if(ichBegehbar(nx,nz)){x=nx;z=nz;f=true}}if(f)break}
 const y=ichBoden(x,z);Object.assign(ICH,{x,z,y,yS:y,vy:0,yaw:C.yaw+Math.PI,pitch:-.15,tasten:{},alt:{fov:cam.fov,near:cam.near,dist:C.tdist}});
 cam.fov=SET.fovIch||75;cam.near=.04;cam.updateProjectionMatrix();C.tdist=C.dist=20;
 $('ichKreuz').hidden=false;document.body.classList.add('ich');ichFangen();
 toast('Ich-Perspektive: Maus umsehen · WASD laufen · Klick baut oder wählt aus · Alt gibt den Zeiger frei · P zurück')}
function ichAus(){if(!ICH.an)return;ICH.an=false;const a=ICH.alt;cam.fov=a.fov;cam.near=a.near;cam.updateProjectionMatrix();
 C.tx=C.x=ICH.x;C.tz=C.z=ICH.z;C.tdist=C.dist=Math.max(30,a.dist);C.tyaw=C.yaw=ICH.yaw-Math.PI;
 $('ichKreuz').hidden=true;document.body.classList.remove('ich','ichFrei');if(ichGefangen())document.exitPointerLock()}
// Fadenkreuz und Hinweis
{const d=document.createElement('div');d.id='ichKreuz';d.hidden=true;d.innerHTML='<div class="ichPunkt"></div><div class="ichHilfe" id="ichHilfe"></div>';document.body.appendChild(d);
 const s=document.createElement('style');s.textContent='#ichKreuz{position:fixed;inset:0;pointer-events:none;z-index:50}#ichKreuz .ichPunkt{position:absolute;left:50%;top:50%;width:6px;height:6px;margin:-3px 0 0 -3px;border-radius:50%;background:#fff;box-shadow:0 0 0 1.5px rgba(0,0,0,.55)}body.ichFrei #ichKreuz .ichPunkt{display:none}#ichKreuz .ichHilfe{position:absolute;left:50%;top:14px;transform:translateX(-50%);font:13px system-ui,sans-serif;color:#fff;background:rgba(0,0,0,.45);padding:5px 12px;border-radius:6px;white-space:nowrap}body.ich #mini{visibility:hidden}';document.head.appendChild(s)}
function ichHilfe(){const h=$('ichHilfe');if(!h)return;const t=ichGefangen()?'P: Draufsicht · Alt: Mauszeiger · Umschalt: rennen · Leertaste: springen':'Mauszeiger frei – Klick ins Bild zum Umsehen · P: Draufsicht';if(h.textContent!==t)h.textContent=t;document.body.classList.toggle('ichFrei',!ichGefangen())}
// Tasten: Bewegung abfangen, alles andere (Werkzeuge, Drehen, Abriss …) geht an die normale Bedienung
const ICH_BEWEG=new Set(['w','a','s','d','arrowup','arrowdown','arrowleft','arrowright','shift',' ']);
addEventListener('keydown',ev=>{if(ev.target.tagName==='INPUT')return;const k=ev.key.toLowerCase();
 if(k==='p'&&!ev.repeat&&!SHELL.titel&&$('menu').hidden&&$('lw').hidden){ev.preventDefault();ev.stopImmediatePropagation();ICH.an?ichAus():ichAn();return}
 if(!ICH.an)return;
 if(k==='alt'){ev.preventDefault();ev.stopImmediatePropagation();if(ichGefangen())document.exitPointerLock();else ichFangen();return}
 if(!ICH_BEWEG.has(k))return;ICH.tasten[k]=true;if(k===' '&&ICH.boden&&!ev.repeat){ICH.vy=2.9;ICH.boden=false}ev.preventDefault();ev.stopImmediatePropagation()},true);
addEventListener('keyup',ev=>{if(!ICH.an)return;const k=ev.key.toLowerCase();ICH.tasten[k]=false;if(ICH_BEWEG.has(k)||k==='alt'){ev.preventDefault();ev.stopImmediatePropagation()}},true);
addEventListener('blur',()=>{ICH.tasten={}});
// Maus: umsehen. Einzelne riesige Sprünge (bekannter Fehler mancher Browser beim gefangenen Zeiger) werden verworfen.
document.addEventListener('mousemove',ev=>{if(!ICH.an||!ichGefangen())return;const mx=ev.movementX,my=ev.movementY;if(Math.abs(mx)>300||Math.abs(my)>300)return;
 const e=.0021*(SET.mausIch||1);ICH.yaw-=mx*e;ICH.pitch=T.MathUtils.clamp(ICH.pitch-my*e*(SET.mausUm?-1:1),-1.5,1.5)});
// Klicks: bei freiem Zeiger fängt ein Klick ins Bild ihn wieder; mittlere Taste und Mausrad drehen nicht an der Draufsicht-Kamera
canvas.addEventListener('pointerdown',ev=>{if(!ICH.an)return;if(!ichGefangen()||ev.button===1){ev.stopImmediatePropagation();ev.preventDefault();if(!ichGefangen())ichFangen()}},{capture:true});
canvas.addEventListener('wheel',ev=>{if(!ICH.an)return;ev.stopImmediatePropagation();ev.preventDefault();if(tool&&tool!=='x')rot=(rot+(ev.deltaY>0?1:3))%4},{capture:true,passive:false});
// Zeigen: im Ich-Modus zielt alles auf die Bildmitte; der Strahl trifft auch Gebäudewände, nicht nur den Boden dahinter
{const _p=pick;pick=function(ev){if(!ICH.an)return _p(ev);
 const r=canvas.getBoundingClientRect(),c=ichGefangen()?{clientX:r.left+r.width/2,clientY:r.top+r.height/2}:ev;ndc.set((c.clientX-r.left)/r.width*2-1,-(c.clientY-r.top)/r.height*2+1);ray.setFromCamera(ndc,cam);
 const o=ray.ray.origin,d=ray.ray.direction;let s=.05;for(let i=0;i<900;i++){const x=o.x+d.x*s,y=o.y+d.y*s,z=o.z+d.z*s,tx=Math.floor(x),tz=Math.floor(z),g=YL(Lv(tx,tz));
  if(y<=g)return[x,z];const e=at(tx,tz);if(e&&!isBelt(e)&&y<=g+ichHoehe(e))return[x,z];if(y<-2||s>60)return null;s+=.04+s*.012}return null}}
function ichHoehe(e){const s=K[e.k].s;return e.k==='mast'?3.6:e.k==='grossmast'?5.9:s>=3?2.6:s===2?1.4:.7}
// Nach einer Auswahl öffnet sich ein Fenster: Zeiger freigeben, damit man darin klicken kann
{const _s=select;select=function(e){_s(e);if(ICH.an&&e&&ichGefangen())document.exitPointerLock()}}
{const _h=halleZeigen;halleZeigen=function(i){_h(i);if(ICH.an&&i&&ichGefangen())document.exitPointerLock()}}
// Laufen mit einfacher Kollision (Achsen getrennt, damit man an Wänden entlanggleitet)
function ichLaufen(dt){const t=ICH.tasten;let f=0,s=0;if(t.w||t.arrowup)f+=1;if(t.s||t.arrowdown)f-=1;if(t.a||t.arrowleft)s-=1;if(t.d||t.arrowright)s+=1;
 const v=(t.shift?4.2:1.7)*dt,l=Math.hypot(f,s)||1,sy=Math.sin(ICH.yaw),cy=Math.cos(ICH.yaw),R=ICH.R;
 const dx=(-sy*f+cy*s)/l*v,dz=(-cy*f-sy*s)/l*v;
 const frei=(x,z)=>ichBegehbar(x+R,z+R)&&ichBegehbar(x-R,z+R)&&ichBegehbar(x+R,z-R)&&ichBegehbar(x-R,z-R);
 if(dx&&frei(ICH.x+dx,ICH.z))ICH.x+=dx;if(dz&&frei(ICH.x,ICH.z+dz))ICH.z+=dz;
 const b=ichBoden(ICH.x,ICH.z);ICH.vy-=9*dt;ICH.y+=ICH.vy*dt;if(ICH.y<=b){ICH.y=b;ICH.vy=0;ICH.boden=true}else if(ICH.y-b>.03)ICH.boden=false;
 // Augenhöhe gleitet über Stufen (Fundamentkanten), statt zu springen
 ICH.yS+=(ICH.y-ICH.yS)*Math.min(1,dt*(ICH.boden?14:60));if(Math.abs(ICH.y-ICH.yS)>1.5)ICH.yS=ICH.y}
{const _p=panKeys;panKeys=function(dt){if(ICH.an){ichLaufen(dt);return}_p(dt)}}
{const _c=camUp;camUp=function(dt){if(!ICH.an)return _c(dt);
 // Gelände, Schatten und Feinheiten folgen dem Standort
 C.tx=C.x=ICH.x;C.tz=C.z=ICH.z;C.tdist=C.dist=20;_c(dt);
 cam.position.set(ICH.x,ICH.yS+ICH.AUGE,ICH.z);cam.rotation.set(ICH.pitch,ICH.yaw,0,'YXZ');cam.updateMatrixWorld();
 // Ziel unter dem Fadenkreuz laufend nachführen, auch wenn sich nur der Spieler bewegt
 if(ichGefangen()){const r=canvas.getBoundingClientRect(),ev={clientX:r.left+r.width/2,clientY:r.top+r.height/2};const w=pick(ev);hoverT=w?[Math.floor(w[0]),Math.floor(w[1])]:null;
  if(w){const sz=tool&&tool!=='x'?K[tool].s:1;hover=tileOf(w,sz);if(drag&&!drag.x)drag.b=hover.slice()}}
 ichHilfe()}}
// Menü, Leitwarte oder Titel öffnen: Ich-Perspektive beenden
setInterval(()=>{if(ICH.an&&(SHELL.titel||!$('menu').hidden||!$('lw').hidden))ichAus()},300);
// Nicht auf den eigenen Standort bauen
{const _cp=canPlace;canPlace=function(k,x,y){if(ICH.an&&!BK(k)&&k!=='strasse'&&k!=='gleis'){const R=ICH.R;for(const[a,b]of foot(k,x,y))if(ICH.x+R>a&&ICH.x-R<a+1&&ICH.z+R>b&&ICH.z-R<b+1)return false}return _cp(k,x,y)}}
