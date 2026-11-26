/* ====== Arbeiter aus Blender ======
   Ersetzt die Figur aus Grundkörpern (44-bessere-figuren.js) durch das Modell aus blender/arbeiter.py:
   Sicherheitsschuhe, Arbeitshose, Hemd, Warnweste mit Reflexstreifen, Handschuhe, Gesicht, Schutzhelm.
   Die Attribute aT (Gelenke) und aV (Westenfarbe je Aufgabe) bleiben gleich, die Laufbewegung im Shader ebenso. */
(function(){if(typeof FOTO==='undefined'||!FOTO.arbeiter||!UM.figur)return;const d=FOTO.arbeiter,g=UM.figur.geometry;
 const a=(s,n)=>new T.BufferAttribute(b64(s,Float32Array),n);
 g.setAttribute('position',a(d.p,3));g.setAttribute('normal',a(d.n,3));g.setAttribute('color',a(d.c,3));g.setAttribute('aT',a(d.aT,1));g.setAttribute('aV',a(d.aV,1));
 g.setIndex(null);g.computeBoundingSphere();UM.figur.material.roughness=.7})();
