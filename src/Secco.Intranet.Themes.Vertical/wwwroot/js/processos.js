// Página do caso de processo: marcar um item da etapa sem recarregar a página. Sem JavaScript, ou se
// o envio em segundo plano falhar, o formulário de cada item segue pelo caminho normal (POST e volta
// para a etapa), então nada depende deste script. O servidor responde em JSON quando o pedido traz
// X-Requested-With: fetch; aqui só se atualiza a tela: o item, quem marcou, e o "Concluir etapa".
(function () {
  'use strict';

  function atualizarEtapa(etapa) {
    var botoes = etapa.querySelectorAll('[data-processo-item] button[aria-pressed]');
    var todos = Array.prototype.every.call(botoes, function (botao) {
      return botao.getAttribute('aria-pressed') === 'true';
    });
    var concluir = etapa.querySelector('[data-processo-concluir]');
    var aviso = etapa.querySelector('[data-processo-pendentes]');

    if (concluir) { concluir.disabled = !todos; }
    if (aviso) { aviso.hidden = todos; }
  }

  function aplicar(formulario, resposta) {
    var botao = formulario.querySelector('button[aria-pressed]');
    var campo = formulario.querySelector('input[name="marcado"]');
    var item = formulario.closest('.sc-processos__item');
    var etapa = formulario.closest('[data-processo-etapa]');

    if (botao) { botao.setAttribute('aria-pressed', resposta.marcado ? 'true' : 'false'); }
    // O próximo clique pede o contrário do estado atual.
    if (campo) { campo.value = resposta.marcado ? 'false' : 'true'; }

    if (item) {
      item.classList.toggle('is-marcado', resposta.marcado);
      var quem = item.querySelector('[data-processo-quem]');
      if (quem) {
        quem.textContent = resposta.quem || '';
        quem.hidden = !resposta.quem;
      }
    }

    if (etapa) { atualizarEtapa(etapa); }
  }

  document.addEventListener('submit', function (evento) {
    var formulario = evento.target;
    if (!formulario || !formulario.hasAttribute || !formulario.hasAttribute('data-processo-item') || !window.fetch) { return; }

    evento.preventDefault();
    if (formulario.getAttribute('data-enviando')) { return; }
    formulario.setAttribute('data-enviando', 'true');

    fetch(formulario.action, {
      method: 'POST',
      body: new FormData(formulario),
      headers: { 'X-Requested-With': 'fetch' },
      credentials: 'same-origin'
    }).then(function (resposta) {
      if (!resposta.ok) { throw new Error('recusado'); }
      return resposta.json();
    }).then(function (dados) {
      aplicar(formulario, dados);
      formulario.removeAttribute('data-enviando');
    }).catch(function () {
      // Recusa ou falha de rede: envia do jeito normal, e a página mostra a mensagem do servidor.
      formulario.removeAttribute('data-enviando');
      formulario.submit();
    });
  });
})();
