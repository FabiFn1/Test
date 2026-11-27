/* ====== Fahrzeuge und Rohrleitungen aus Blender ======
   Lok und Wagen (Züge), Gabelstapler und die Rohrleitungsteile bekommen die in Blender gebauten Modelle
   (blender/fahrzeuge.py, blender/strecke.py). Drohne, Rakete, Gleis und Kreuzung laufen schon über MODELS (16c). */
(function(){if(typeof BLENDER==='undefined')return;const atl=k=>mats['Atlas_'+k];
 const tausche=(m,k)=>{const q=MODELS[k]&&MODELS[k][0];if(!m||!q||!atl(k))return;m.geometry=q.g;m.material=atl(k)};
 // Züge: Teile der Lok und der Wagen durch das eine Atlas-Teil ersetzen, übrige Instanzen ausblenden
 for(const[k,l]of[['lok','lokI'],['wagen','wagI']]){const L=ZUGM[l];if(!L||!MODELS[k])continue;tausche(L[0],k);for(let i=1;i<L.length;i++){scene.remove(L[i]);L[i].count=0}ZUGM[l]=[L[0]]}
 tausche(UM.stapler,'stapler');
 tausche(ROHR.halb,'rohr_halb');tausche(ROHR.knoten,'rohr_knoten');tausche(ROHR.flansch,'rohr_flansch');tausche(ROHR.stuetze,'rohr_stuetze')})();
