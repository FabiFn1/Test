/* ====== Ich-Perspektive (zum Ansehen der Fabrik aus der Nähe) ======
   Taste P schaltet um. Maus: umsehen (Mauszeiger wird gefangen), W A S D: laufen, Umschalt: rennen, Leertaste: springen.
   Esc oder P: zurück zur Draufsicht. Gebäude sind fest, Bänder und Straßen kann man betreten.
   Augenhöhe wie die Arbeiter im Werk (ein Feld ≈ vier Meter). Bauen ist in dieser Ansicht aus. */
const ICH={an:false,x:0,z:0,y:0,vy:0,yaw:0,pitch:0,tasten:{},alt:null,AUGE:.42,boden:true};
const ICH_FREI={strasse:1,gleis:1};
function ichBegehbar(x,z){const i=Math.floor(z)*N+Math.floor(x);if(x<1||z<1||x>=N-1||z>=N-1||TER[i]<1)return false;const e=at(Math.floor(x),Math.floor(z));return!e||isBelt(e)||!!ICH_FREI[e.k]}
function ichBoden(x,z){return YL(Lv(Math.floor(x),Math.floor(z)))}
function ichAn(){if(ICH.an||!G||SHELL.titel)return;ICH.an=true;
 // Startpunkt: Mitte des Bildschirms, auf das nächste freie Feld gesetzt
 let x=C.x,z=C.z;for(let r=0;r<30&&!ichBegehbar(x,z);r++){let f=false;for(let a=0;a<16&&!f;a++){const q=a/16*6.283,nx=C.x+Math.cos(q)*r,nz=C.z+Math.sin(q)*r;if(ichBegehbar(nx,nz)){x=nx;z=nz;f=true}}if(f)break}
 Object.assign(ICH,{x,z,y:ichBoden(x,z),vy:0,yaw:C.yaw+Math.PI,pitch:0,tasten:{},alt:{fov:cam.fov,near:cam.near,dist:C.tdist}});
 cam.fov=70;cam.near=.03;cam.updateProjectionMatrix();C.tdist=C.dist=20;
 $('ichKreuz').hidden=false;document.body.classList.add('ich');try{canvas.requestPointerLock()}catch(e){}
 toast('Ich-Perspektive: Maus umsehen · WASD laufen · Umschalt rennen · Leertaste springen · P oder Esc zurück')}
function ichAus(){if(!ICH.an)return;ICH.an=false;const a=ICH.alt;cam.fov=a.fov;cam.near=a.near;cam.updateProjectionMatrix();
 C.tx=C.x=ICH.x;C.tz=C.z=ICH.z;C.tdist=C.dist=Math.max(30,a.dist);C.tyaw=C.yaw=ICH.yaw-Math.PI;
 $('ichKreuz').hidden=true;document.body.classList.remove('ich');if(document.pointerLockElement)document.exitPointerLock()}
// Fadenkreuz und Hinweis
{const d=document.createElement('div');d.id='ichKreuz';d.hidden=true;d.innerHTML='<div class="ichPunkt"></div><div class="ichHilfe">P / Esc: zurück · Umschalt: rennen · Leertaste: springen</div>';document.body.appendChild(d);
 const s=document.createElement('style');s.textContent='#ichKreuz{position:fixed;inset:0;pointer-events:none;z-index:50}#ichKreuz .ichPunkt{position:absolute;left:50%;top:50%;width:6px;height:6px;margin:-3px 0 0 -3px;border-radius:50%;background:#fff;box-shadow:0 0 0 1.5px rgba(0,0,0,.55)}#ichKreuz .ichHilfe{position:absolute;left:50%;bottom:18px;transform:translateX(-50%);font:13px system-ui,sans-serif;color:#fff;background:rgba(0,0,0,.45);padding:5px 12px;border-radius:6px}body.ich #leiste,body.ich #mini,body.ich #ms,body.ich #insp,body.ich #tip{visibility:hidden}';document.head.appendChild(s)}
// Tasten: in der Ich-Perspektive vor allen anderen Bedienungen abfangen
addEventListener('keydown',ev=>{if(ev.target.tagName==='INPUT')return;const k=ev.key.toLowerCase();
 if(k==='p'&&!ev.repeat&&!SHELL.titel&&$('menu').hidden&&$('lw').hidden){ev.preventDefault();ev.stopImmediatePropagation();ICH.an?ichAus():ichAn();return}
 if(!ICH.an)return;if(k==='escape'){ichAus();ev.preventDefault();ev.stopImmediatePropagation();return}
 ICH.tasten[k]=true;if(k===' '&&ICH.boden){ICH.vy=2.2;ICH.boden=false}ev.preventDefault();ev.stopImmediatePropagation()},true);
addEventListener('keyup',ev=>{if(ICH.an)ICH.tasten[ev.key.toLowerCase()]=false},true);
// Maus: umsehen; Klicks und Mausrad gehen nicht an das Bauen
document.addEventListener('mousemove',ev=>{if(!ICH.an||document.pointerLockElement!==canvas)return;ICH.yaw-=ev.movementX*.0022*(SET.kamera||1);ICH.pitch=T.MathUtils.clamp(ICH.pitch-ev.movementY*.0022*(SET.kamera||1),-1.45,1.45)});
for(const t of['pointerdown','pointerup','click','wheel','contextmenu'])canvas.addEventListener(t,ev=>{if(!ICH.an)return;ev.stopImmediatePropagation();ev.preventDefault();if(t==='pointerdown'&&document.pointerLockElement!==canvas)try{canvas.requestPointerLock()}catch(e){}},{capture:true,passive:false});
// Esc beendet den gefangenen Mauszeiger im Browser selbst: dann zurück zur Draufsicht
document.addEventListener('pointerlockchange',()=>{if(ICH.an&&document.pointerLockElement!==canvas)ichAus()});
// Laufen mit einfacher Kollision (Achsen getrennt, damit man an Wänden entlanggleitet)
function ichLaufen(dt){const t=ICH.tasten;let f=0,s=0;if(t.w||t.arrowup)f+=1;if(t.s||t.arrowdown)f-=1;if(t.a||t.arrowleft)s-=1;if(t.d||t.arrowright)s+=1;
 const v=(t.shift?3.6:1.3)*dt,l=Math.hypot(f,s)||1,sy=Math.sin(ICH.yaw),cy=Math.cos(ICH.yaw);
 // Blickrichtung: -z im Kameraraum, gedreht um yaw
 const dx=(-sy*f+cy*s)/l*v,dz=(-cy*f-sy*s)/l*v,R=.12;
 const frei=(x,z)=>ichBegehbar(x+R,z+R)&&ichBegehbar(x-R,z+R)&&ichBegehbar(x+R,z-R)&&ichBegehbar(x-R,z-R);
 if(dx&&frei(ICH.x+dx,ICH.z))ICH.x+=dx;if(dz&&frei(ICH.x,ICH.z+dz))ICH.z+=dz;
 const b=ichBoden(ICH.x,ICH.z);ICH.vy-=7*dt;ICH.y+=ICH.vy*dt;if(ICH.y<=b){ICH.y=b;ICH.vy=0;ICH.boden=true}else if(ICH.y-b>.02)ICH.boden=false;
 // Auf Treppen und Fundamente: höchstens eine kleine Stufe gleitend
 if(ICH.boden&&b>ICH.y)ICH.y=b}
{const _p=panKeys;panKeys=function(dt){if(ICH.an){ichLaufen(dt);return}_p(dt)}}
{const _c=camUp;camUp=function(dt){if(!ICH.an)return _c(dt);
 // Gelände, Schatten und Feinheiten folgen dem Standort
 C.tx=C.x=ICH.x;C.tz=C.z=ICH.z;C.tdist=C.dist=20;_c(dt);
 const wipp=ICH.boden&&(ICH.tasten.w||ICH.tasten.s||ICH.tasten.a||ICH.tasten.d)?Math.sin(performance.now()/(ICH.tasten.shift?70:110))*.008:0;
 cam.position.set(ICH.x,ICH.y+ICH.AUGE+wipp,ICH.z);cam.rotation.set(ICH.pitch,ICH.yaw,0,'YXZ')}}
// Menü, Leitwarte oder Titel öffnen: Ich-Perspektive beenden
setInterval(()=>{if(ICH.an&&(SHELL.titel||!$('menu').hidden||!$('lw').hidden))ichAus()},300);
