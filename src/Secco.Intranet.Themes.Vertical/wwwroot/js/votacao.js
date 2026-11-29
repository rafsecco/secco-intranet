// Formulario de aviso: so melhora a tela. Sem JavaScript os campos da votacao e a lista de setores
// aparecem sempre e o formulario funciona do mesmo jeito (o servidor ignora o que nao vale para o
// tipo e para a visibilidade escolhidos); aqui eles so aparecem quando fazem sentido.
(function () {
  'use strict';

  // Mostra o bloco quando o valor do select e o que o bloco declara no atributo data-*.
  function ligar(bloco, atributo, select) {
    function atualizar() {
      bloco.hidden = select.value !== bloco.getAttribute(atributo);
    }

    select.addEventListener('change', atualizar);
    atualizar();
  }

  var tipo = document.getElementById('Form_Tipo');
  var visibilidade = document.getElementById('Form_Visibilidade');

  if (tipo) {
    Array.prototype.forEach.call(document.querySelectorAll('[data-votacao-campos]'), function (bloco) {
      ligar(bloco, 'data-votacao-campos', tipo);
    });
  }

  if (visibilidade) {
    Array.prototype.forEach.call(document.querySelectorAll('[data-votacao-setores]'), function (bloco) {
      ligar(bloco, 'data-votacao-setores', visibilidade);
    });
  }
})();
