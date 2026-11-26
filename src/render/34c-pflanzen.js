/* ====== Pflanzen aus Blender ======
   Tannen aus hängenden Zweigkarten, Laubbäume und Büsche aus Blattbüscheln (gescannte Blätter, CC0), Stämme mit Rindenfoto, Blüten.
   Die Geometrie ersetzt die bisherige an Ort und Stelle (dieselben Objekte), damit Wind, Einfärbung je Instanz,
   Fernkacheln und Abstandsstufen unverändert weiterarbeiten. Quelle: blender/umwelt_karten.py und blender/pflanzen.py. */
(function(){if(typeof FOTO==='undefined'||!FOTO.pflanzen)return;const P=FOTO.pflanzen,lade=new T.TextureLoader();
 const tx=(src,farbig,wdh)=>{const t=lade.load(src);t.anisotropy=8;if(farbig)t.colorSpace=T.SRGBColorSpace;if(wdh)t.wrapS=t.wrapT=T.RepeatWrapping;return t};
 const ersetze=(alt,q)=>{if(!alt||!q)return;const g=geo(q);alt.copy(g);alt.computeBoundingSphere();alt.computeBoundingBox()};
 ersetze(UM.nadelG,P.geo.nadel);ersetze(TREEPARTS()[2][0],P.geo.stamm);ersetze(UM.geo.laubK,P.geo.laubK);ersetze(UM.geo.laubS,P.geo.laubS);ersetze(UM.geo.busch,P.geo.busch);ersetze(UM.geo.blume,P.geo.blume);
 const karte=(m,t,schwelle)=>{m.map=tx(t.farbe,true);m.alphaMap=tx(t.alpha,false);m.alphaTest=schwelle;m.side=T.DoubleSide;m.transparent=false;m.flatShading=false;m.needsUpdate=true};
 karte(UM.nadelM,P.tex.nadel,.42);karte(UM.laubM,P.tex.laub,.45);karte(UM.mat.blume,P.tex.bluete,.5);UM.mat.blume.color.set(0xffffff);
 // Gedruckte Farbe der Blätter ist schon grün; die Einfärbung je Instanz nur noch als leichte Abwandlung
 UM.laubM.color.setScalar(1.05);
 if(FOTO.rinde){const f=tx(FOTO.rinde.farbe,true,true),n=tx(FOTO.rinde.normal,false,true);
  for(const m of[KA.stammM,UM.mat.laubS]){m.map=f;m.normalMap=n;m.color.setScalar(.95);m.flatShading=false;m.needsUpdate=true}}
 /* Shader-Ergänzungen für die Karten:
    – Einfärbung je Instanz nur als Farbton (Helligkeit bleibt die des Fotos), Stärke je Material
    – Transparenz in kleinen Mip-Stufen anheben: sonst werden ferne Zweige und Büschel immer dünner und verschwinden */
 const zusatz=(m,ton)=>{const o=m.onBeforeCompile;m.onBeforeCompile=(sh,r)=>{if(o)o.call(m,sh,r);
   sh.vertexShader=sh.vertexShader.replace('#include <color_vertex>','#include <color_vertex>\n#ifdef USE_INSTANCING_COLOR\n{float hl=max(dot(vColor,vec3(.2126,.7152,.0722)),.002);vColor=mix(vec3(1.),vColor/hl*.72,'+ton.toFixed(2)+');}\n#endif');
   sh.fragmentShader=sh.fragmentShader.replace('#include <alphamap_fragment>','#include <alphamap_fragment>\n#ifdef USE_ALPHAMAP\n{vec2 gr=vAlphaMapUv*1024.;float md=max(dot(dFdx(gr),dFdx(gr)),dot(dFdy(gr),dFdy(gr)));diffuseColor.a*=1.+max(0.,.5*log2(md))*.28;}\n#endif')};
  const k=m.customProgramCacheKey?m.customProgramCacheKey.bind(m):()=>'';m.customProgramCacheKey=()=>k()+'|pfl'+ton;m.needsUpdate=true};
 zusatz(UM.nadelM,.3);zusatz(UM.laubM,.3);zusatz(UM.mat.blume,.95);
 // Gras in Kameranähe (und Schilf am Ufer): Büschel aus dem Gras-Atlas statt einzelner Halme; gh steuert, wie stark der Wind biegt
 if(P.geo.gras&&P.tex.gras){const q=P.geo.gras,g=geo(q),n=g.attributes.position.count;g.setAttribute('gh',new T.BufferAttribute(b64(q.gh,Float32Array),1));g.setAttribute('color',new T.Float32BufferAttribute(new Float32Array(n*3).fill(1),3));
  REAL.grasG.copy(g);REAL.grasG.computeBoundingSphere();karte(REAL.grasM,P.tex.gras,.38);REAL.grasM.color.setScalar(1.7);zusatz(REAL.grasM,.35)}})();
