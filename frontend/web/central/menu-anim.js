// Animação do botão "Recolher menu" (seta que vira as três linhas do menu), no formato Lottie ("hamburguer menu"), tocada pelo lottie_light.min.js.
// O arquivo vai da seta ao menu e volta à seta (quadros 0 a 179, 60 por segundo): cada clique toca só o trecho que leva ao ícone novo.
// Menu aberto: aparece a seta (o clique recolhe). Menu recolhido: aparecem as três linhas (o clique abre).
// Quem pediu "menos movimento" ao Windows vê o ícone trocar sem animação. Sem a biblioteca, MenuAnim.criar devolve null.
(function () {
  'use strict';
  var DADOS = {"v":"5.1.3","fr":60,"ip":0,"op":180,"w":150,"h":150,"nm":"Arrow","ddd":0,"assets":[],"layers":[{"ddd":0,"ind":1,"ty":4,"nm":"Bot","sr":1,"ks":{"o":{"a":0,"k":100,"ix":11},"r":{"a":0,"k":0,"ix":10},"p":{"a":0,"k":[75,119,0],"ix":2},"a":{"a":0,"k":[100,138,0],"ix":1},"s":{"a":0,"k":[100,100,100],"ix":6}},"ao":0,"shapes":[{"ty":"gr","it":[{"ind":0,"ty":"sh","ix":1,"ks":{"a":0,"k":{"i":[[0,0],[0,0]],"o":[[0,0],[0,0]],"v":[[150,138],[50,138]],"c":false},"ix":2},"nm":"Caminho 1","mn":"ADBE Vector Shape - Group","hd":false},{"ty":"st","c":{"a":0,"k":[1,1,1,1],"ix":3},"o":{"a":0,"k":100,"ix":4},"w":{"a":0,"k":20,"ix":5},"lc":2,"lj":1,"ml":10,"nm":"Traçado 1","mn":"ADBE Vector Graphic - Stroke","hd":false},{"ty":"tr","p":{"a":0,"k":[0,0],"ix":2},"a":{"a":0,"k":[0,0],"ix":1},"s":{"a":0,"k":[100,100],"ix":3},"r":{"a":0,"k":0,"ix":6},"o":{"a":0,"k":100,"ix":7},"sk":{"a":0,"k":0,"ix":4},"sa":{"a":0,"k":0,"ix":5},"nm":"Transformar"}],"nm":"Grupo 1","np":2,"cix":2,"ix":1,"mn":"ADBE Vector Group","hd":false},{"ty":"tm","s":{"a":0,"k":0,"ix":1},"e":{"a":1,"k":[{"i":{"x":[0.2],"y":[1]},"o":{"x":[0.6],"y":[0]},"n":["0p2_1_0p6_0"],"t":20,"s":[0],"e":[100]},{"i":{"x":[0.4],"y":[1]},"o":{"x":[0.167],"y":[0]},"n":["0p4_1_0p167_0"],"t":40,"s":[100],"e":[100]},{"i":{"x":[0.899],"y":[1]},"o":{"x":[0.8],"y":[0]},"n":["0p899_1_0p8_0"],"t":120,"s":[100],"e":[0]},{"t":135}],"ix":2},"o":{"a":0,"k":0,"ix":3},"m":1,"ix":2,"nm":"Aparar caminhos 1","mn":"ADBE Vector Filter - Trim","hd":false}],"ip":-2,"op":178,"st":-2,"bm":0},{"ddd":0,"ind":2,"ty":4,"nm":"Top","sr":1,"ks":{"o":{"a":0,"k":100,"ix":11},"r":{"a":0,"k":0,"ix":10},"p":{"a":0,"k":[75,31,0],"ix":2},"a":{"a":0,"k":[100,50,0],"ix":1},"s":{"a":0,"k":[100,100,100],"ix":6}},"ao":0,"shapes":[{"ty":"gr","it":[{"ind":0,"ty":"sh","ix":1,"ks":{"a":0,"k":{"i":[[0,0],[0,0]],"o":[[0,0],[0,0]],"v":[[150,50],[50,50]],"c":false},"ix":2},"nm":"Caminho 1","mn":"ADBE Vector Shape - Group","hd":false},{"ty":"st","c":{"a":0,"k":[1,1,1,1],"ix":3},"o":{"a":0,"k":100,"ix":4},"w":{"a":0,"k":20,"ix":5},"lc":2,"lj":1,"ml":10,"nm":"Traçado 1","mn":"ADBE Vector Graphic - Stroke","hd":false},{"ty":"tr","p":{"a":0,"k":[0,0],"ix":2},"a":{"a":0,"k":[0,0],"ix":1},"s":{"a":0,"k":[100,100],"ix":3},"r":{"a":0,"k":0,"ix":6},"o":{"a":0,"k":100,"ix":7},"sk":{"a":0,"k":0,"ix":4},"sa":{"a":0,"k":0,"ix":5},"nm":"Transformar"}],"nm":"Grupo 3","np":2,"cix":2,"ix":1,"mn":"ADBE Vector Group","hd":false},{"ty":"tm","s":{"a":0,"k":0,"ix":1},"e":{"a":1,"k":[{"i":{"x":[0.2],"y":[1]},"o":{"x":[0.6],"y":[0]},"n":["0p2_1_0p6_0"],"t":20,"s":[0],"e":[100]},{"i":{"x":[0.4],"y":[1]},"o":{"x":[0.167],"y":[0]},"n":["0p4_1_0p167_0"],"t":40,"s":[100],"e":[100]},{"i":{"x":[0.899],"y":[1]},"o":{"x":[0.8],"y":[0]},"n":["0p899_1_0p8_0"],"t":120,"s":[100],"e":[0]},{"t":135}],"ix":2},"o":{"a":0,"k":0,"ix":3},"m":1,"ix":2,"nm":"Aparar caminhos 1","mn":"ADBE Vector Filter - Trim","hd":false}],"ip":-2,"op":178,"st":-2,"bm":0},{"ddd":0,"ind":3,"ty":4,"nm":"Arrow_Tip","sr":1,"ks":{"o":{"a":0,"k":100,"ix":11},"r":{"a":0,"k":0,"ix":10},"p":{"a":0,"k":[75,75,0],"ix":2},"a":{"a":0,"k":[100,94,0],"ix":1},"s":{"a":0,"k":[100,100,100],"ix":6}},"ao":0,"shapes":[{"ty":"gr","it":[{"ind":0,"ty":"sh","ix":1,"ks":{"a":0,"k":{"i":[[0,0],[0,0],[0,0]],"o":[[0,0],[0,0],[0,0]],"v":[[24.521,-44],[-24.521,0],[24.448,44]],"c":false},"ix":2},"nm":"Caminho 1","mn":"ADBE Vector Shape - Group","hd":false},{"ty":"st","c":{"a":0,"k":[1,1,1,1],"ix":3},"o":{"a":0,"k":100,"ix":4},"w":{"a":0,"k":20,"ix":5},"lc":2,"lj":2,"nm":"Traçado 1","mn":"ADBE Vector Graphic - Stroke","hd":false},{"ty":"tr","p":{"a":0,"k":[74.521,94],"ix":2},"a":{"a":0,"k":[0,0],"ix":1},"s":{"a":0,"k":[100,100],"ix":3},"r":{"a":0,"k":0,"ix":6},"o":{"a":0,"k":100,"ix":7},"sk":{"a":0,"k":0,"ix":4},"sa":{"a":0,"k":0,"ix":5},"nm":"Transformar"}],"nm":"Grupo 1","np":2,"cix":2,"ix":1,"mn":"ADBE Vector Group","hd":false},{"ty":"tm","s":{"a":1,"k":[{"i":{"x":[0.2],"y":[1]},"o":{"x":[0.6],"y":[0]},"n":["0p2_1_0p6_0"],"t":20,"s":[0],"e":[50]},{"i":{"x":[0.4],"y":[1]},"o":{"x":[0.167],"y":[0]},"n":["0p4_1_0p167_0"],"t":35,"s":[50],"e":[50]},{"i":{"x":[0.4],"y":[1]},"o":{"x":[0.8],"y":[0]},"n":["0p4_1_0p8_0"],"t":120,"s":[50],"e":[0]},{"t":140}],"ix":1},"e":{"a":1,"k":[{"i":{"x":[0.2],"y":[1]},"o":{"x":[0.6],"y":[0]},"n":["0p2_1_0p6_0"],"t":20,"s":[100],"e":[50]},{"i":{"x":[0.4],"y":[1]},"o":{"x":[0.167],"y":[0]},"n":["0p4_1_0p167_0"],"t":35,"s":[50],"e":[50]},{"i":{"x":[0.4],"y":[1]},"o":{"x":[0.8],"y":[0]},"n":["0p4_1_0p8_0"],"t":120,"s":[50],"e":[100]},{"t":140}],"ix":2},"o":{"a":0,"k":0,"ix":3},"m":1,"ix":2,"nm":"Aparar caminhos 1","mn":"ADBE Vector Filter - Trim","hd":false}],"ip":0,"op":180,"st":0,"bm":0},{"ddd":0,"ind":4,"ty":4,"nm":"Arrow_Body","sr":1,"ks":{"o":{"a":0,"k":100,"ix":11},"r":{"a":0,"k":0,"ix":10},"p":{"a":0,"k":[75,75,0],"ix":2},"a":{"a":0,"k":[100,94,0],"ix":1},"s":{"a":0,"k":[100,100,100],"ix":6}},"ao":0,"shapes":[{"ty":"gr","it":[{"ind":0,"ty":"sh","ix":1,"ks":{"a":0,"k":{"i":[[0,0],[0,0]],"o":[[0,0],[0,0]],"v":[[150.001,94],[50.001,94]],"c":false},"ix":2},"nm":"Caminho 1","mn":"ADBE Vector Shape - Group","hd":false},{"ty":"st","c":{"a":0,"k":[1,1,1,1],"ix":3},"o":{"a":0,"k":100,"ix":4},"w":{"a":0,"k":20,"ix":5},"lc":2,"lj":1,"ml":10,"nm":"Traçado 1","mn":"ADBE Vector Graphic - Stroke","hd":false},{"ty":"tr","p":{"a":0,"k":[0,0],"ix":2},"a":{"a":0,"k":[0,0],"ix":1},"s":{"a":0,"k":[100,100],"ix":3},"r":{"a":0,"k":0,"ix":6},"o":{"a":0,"k":100,"ix":7},"sk":{"a":0,"k":0,"ix":4},"sa":{"a":0,"k":0,"ix":5},"nm":"Transformar"}],"nm":"Grupo 2","np":2,"cix":2,"ix":1,"mn":"ADBE Vector Group","hd":false}],"ip":0,"op":180,"st":0,"bm":0}],"markers":[]};
  var SETA = 0, MENU = 40;                   // quadros parados
  // O lottie para um quadro antes do fim do trecho: os trechos vão até um pouco depois, onde o desenho já está parado.
  var PARA_MENU = [20, 46], PARA_SETA = [120, 146];
  var calmo = window.matchMedia ? window.matchMedia('(prefers-reduced-motion: reduce)') : null;

  window.MenuAnim = {
    // tam em px; recolhido: true para começar mostrando as três linhas. Devolve { caixa, ir(recolhido, animar) } ou null.
    criar: function (tam, recolhido) {
      if (!window.lottie) return null;
      var caixa = document.createElement('span');
      caixa.className = 'menu-anim';
      caixa.setAttribute('aria-hidden', 'true');
      caixa.style.width = caixa.style.height = tam + 'px';
      var a;
      try {
        a = window.lottie.loadAnimation({ container: caixa, renderer: 'svg', loop: false, autoplay: false,
          animationData: JSON.parse(JSON.stringify(DADOS)), rendererSettings: { preserveAspectRatio: 'xMidYMid meet' } });
        a.goToAndStop(recolhido ? MENU : SETA, true);
      } catch (e) { return null; }
      var atual = !!recolhido;
      return {
        caixa: caixa,
        ir: function (paraMenu, animar) {
          paraMenu = !!paraMenu;
          if (paraMenu === atual) return;
          atual = paraMenu;
          if (!animar || (calmo && calmo.matches)) { a.goToAndStop(paraMenu ? MENU : SETA, true); return; }
          a.playSegments(paraMenu ? PARA_MENU : PARA_SETA, true);
        },
      };
    },
  };
})();
