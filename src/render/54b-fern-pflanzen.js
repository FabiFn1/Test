/* ====== Pflanzen in den Fernkacheln: einfache, undurchsichtige Formen ======
   Die Blender-Pflanzen bestehen aus vielen durchsichtigen Karten. Bis zum Horizont gezeichnet (Ich-Perspektive)
   liegen davon zehntausende hintereinander – das kostet die Grafikkarte sehr viel. In den Fernkacheln (ab etwa 60 Feldern
   Abstand) stehen deshalb einfache Kegel und Kugeln mit passenden Farben; Büsche, Blumen und Schilf entfallen dort ganz. */
const FERNPFL=(function(){const kegel=(r,h,y)=>{const g=new T.ConeGeometry(r,h,7);g.translate(0,y,0);return g};
 // Tanne: gleiche Höhe und Breite wie die Kartenkrone (Bezug: Teilmitte 3,4 über dem Boden)
 const nadel=mergeGeo([[kegel(2.1,2.6,-1.6),MX(0,0,0)],[kegel(1.6,2.4,-.2),MX(0,0,0)],[kegel(1.05,2.3,1.2),MX(0,0,0)],[kegel(.55,1.8,2.6),MX(0,0,0)]]);
 const ico=(r,x,y,z)=>{const g=new T.IcosahedronGeometry(r,1);g.translate(x,y,z);return g};
 const laub=mergeGeo([[ico(1.05,0,2.5,0),MX(0,0,0)],[ico(.8,.6,2.1,.2),MX(0,0,0)],[ico(.78,-.5,2.2,-.35),MX(0,0,0)],[ico(.7,.1,3.1,-.1),MX(0,0,0)]]);
 const mat=(c)=>new T.MeshStandardMaterial({color:c,roughness:.95,metalness:0,envMapIntensity:.45});
 return{nadel,laub,nadelM:mat(0x2a4128),laubM:mat(0x4f6e30),weg:new Set([UM.geo.busch,UM.geo.blume,REAL.grasG])}})();
{const _fb=fernBauen;fernBauen=function(bi,bj){const k=_fb(bi,bj);
  for(const m of k.gr.children){if(!m.isInstancedMesh)continue;
   if(m.geometry===UM.nadelG){m.geometry=FERNPFL.nadel;m.material=FERNPFL.nadelM}
   else if(m.geometry===UM.geo.laubK){m.geometry=FERNPFL.laub;m.material=FERNPFL.laubM}
   else if(FERNPFL.weg.has(m.geometry))m.visible=false}
  return k}}
