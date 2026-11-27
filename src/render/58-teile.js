/* ====== Teile auf den Bändern: elf Formen aus Blender ======
   Brocken, Platte, Spule, Chip, Kolben, Fass, Zahnrad, Stangenbündel, Akku, Roboter und Kiste (blender/teile.py),
   passend zu den Symbolen der Oberfläche (iconArt). Teile mit aV = 1 werden in der Farbe des Materials eingefärbt,
   Holz, Beschläge, Chips und Glas behalten ihre eigene Farbe.
   Aus der Ferne (weit herausgezoomt) zeigen dieselben Netze einfache Grundkörper: Bei zehntausenden Teilen spart das viel. */
(function(){if(typeof FOTO==='undefined'||!FOTO.teile)return;const D=FOTO.teile,a=(s,n)=>new T.BufferAttribute(b64(s,Float32Array),n);
 const NAH={},FERN={};
 // Einfache Grundkörper (mit Farbe 1 und aV 1), Unterkante wie die Blender-Formen bei −0,06
 const einfach=(g,h)=>{g.translate(0,-.06+h/2,0);const n=g.attributes.position.count;g.setAttribute('color',new T.Float32BufferAttribute(new Float32Array(n*3).fill(1),3));g.setAttribute('aV',new T.Float32BufferAttribute(new Float32Array(n).fill(1),1));return g.index?g.toNonIndexed():g};
 const FERNG={brocken:()=>einfach(new T.DodecahedronGeometry(.14),.22),platte:()=>einfach(new T.BoxGeometry(.32,.07,.32),.07),chip:()=>einfach(new T.BoxGeometry(.3,.03,.24),.03),
  stab:()=>einfach(new T.BoxGeometry(.34,.16,.2),.16),kiste:()=>einfach(new T.BoxGeometry(.27,.22,.27),.22),akku:()=>einfach(new T.BoxGeometry(.24,.2,.16),.2),figur:()=>einfach(new T.BoxGeometry(.16,.27,.14),.27)};
 const rund=()=>einfach(new T.CylinderGeometry(.13,.13,.26,8),.26);
 const mat=new T.MeshStandardMaterial({vertexColors:true,roughness:.5,metalness:.25,envMapIntensity:.9});
 mat.onBeforeCompile=sh=>{sh.vertexShader=sh.vertexShader.replace('#include <common>','#include <common>\nattribute float aV;')
  .replace('#include <color_vertex>','vColor=vec3(1.);\n#ifdef USE_COLOR\nvColor*=color;\n#endif\n#ifdef USE_INSTANCING_COLOR\nvColor*=mix(vec3(1.),instanceColor,aV);\n#endif')};
 mat.customProgramCacheKey=()=>'teile';
 for(const f in D){const g=new T.BufferGeometry();g.setAttribute('position',a(D[f].p,3));g.setAttribute('normal',a(D[f].n,3));g.setAttribute('color',a(D[f].c,3));g.setAttribute('aV',a(D[f].aV,1));g.computeBoundingSphere();
  NAH[f]=g;FERN[f]=(FERNG[f]||rund)();
  const platz=f==='brocken'||f==='platte'?40000:16000,m=new T.InstancedMesh(g,mat,platz);m.count=0;m.frustumCulled=false;m.castShadow=false;m.setColorAt(0,new T.Color(1,1,1));scene.add(m);
  IM[f]=m;IP[f]=new SW.InstanzPuffer(m,platz);IP_NETZE.push(m)}
 // Die alten Grundformen werden nicht mehr gebraucht
 for(const t of['lump','plate','part']){const m=IM[t];if(!m)continue;scene.remove(m);m.dispose();const i=IP_NETZE.indexOf(m);if(i>=0)IP_NETZE.splice(i,1);delete IP[t];delete IM[t]}
 for(const k in ITEMS)IFORM[k]=D[iconArt(k)]?iconArt(k):'kiste';
 // Die Kiste, die Arbeiter tragen: dieselbe Holzkiste, verkleinert
 if(UM.kiste&&NAH.kiste){const g=NAH.kiste.clone();g.scale(.45,.45,.45);UM.kiste.geometry=g;UM.kiste.material=mat}
 // Nah oder fern: Netz austauschen, sobald die Kamera die Schwelle überschreitet (Ich-Perspektive ist immer nah)
 let nah=null;const _r=renderBild;renderBild=function(){const n=C.dist<70;if(n!==nah){nah=n;for(const f in D)IM[f].geometry=n?NAH[f]:FERN[f]}_r()}})();
