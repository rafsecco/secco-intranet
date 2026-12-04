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

// Mural e página da publicação: votar sem recarregar. O formulário vai em segundo plano com
// X-Requested-With: fetch; o servidor devolve a parte do cartão que muda (contagem, opção marcada,
// "Seu voto foi registrado") e ela entra no lugar da antiga. Na votação aberta o voto vale ao clicar
// na opção, como numa enquete, e o botão some; na secreta, que não deixa trocar, o botão confirma.
// Uma recusa (409) mostra a mensagem do servidor dentro do cartão; falha de rede envia do jeito
// normal. Sem JavaScript, nada muda: o botão aparece e o formulário funciona.
(function () {
  'use strict';

  function mostrarErro(formulario, mensagem) {
    var campo = formulario.querySelector('[data-votacao-erro]');
    if (!campo) { formulario.submit(); return; }
    campo.textContent = mensagem;
    campo.hidden = false;
  }

  // Na aberta, o botão só serve a quem está sem JavaScript.
  function prepararAutomaticos(raiz) {
    Array.prototype.forEach.call(raiz.querySelectorAll('[data-votacao-tipo="aberta"] [data-votacao-botao]'), function (botao) {
      botao.hidden = true;
    });
  }

  function enviar(formulario) {
    var estado = formulario.closest('[data-votacao-estado]');
    if (!estado || !window.fetch) { formulario.submit(); return; }
    if (formulario.getAttribute('data-enviando')) { return; }
    formulario.setAttribute('data-enviando', 'true');

    var botao = formulario.querySelector('[data-votacao-botao]');
    if (botao) { botao.disabled = true; }

    fetch(formulario.action, {
      method: 'POST',
      body: new FormData(formulario),
      headers: { 'X-Requested-With': 'fetch' },
      credentials: 'same-origin'
    }).then(function (resposta) {
      if (resposta.status === 409) {
        return resposta.json().then(function (dados) {
          formulario.removeAttribute('data-enviando');
          if (botao) { botao.disabled = false; }
          mostrarErro(formulario, (dados && dados.erro) || 'Não foi possível registrar o voto.');
        });
      }

      if (!resposta.ok) { throw new Error('falhou'); }

      return resposta.text().then(function (html) {
        estado.innerHTML = html;
        prepararAutomaticos(estado);
      });
    }).catch(function () {
      formulario.removeAttribute('data-enviando');
      formulario.submit();
    });
  }

  document.addEventListener('submit', function (evento) {
    var formulario = evento.target;
    if (!formulario || !formulario.hasAttribute || !formulario.hasAttribute('data-votacao-form')) { return; }
    if (!formulario.closest('[data-votacao-estado]') || !window.fetch) { return; }

    evento.preventDefault();
    enviar(formulario);
  });

  // Aberta: escolher a opção já é votar (e, na escolha múltipla, cada caixa marcada ou desmarcada).
  document.addEventListener('change', function (evento) {
    var campo = evento.target;
    var formulario = campo && campo.closest ? campo.closest('[data-votacao-tipo="aberta"]') : null;
    if (!formulario || campo.name !== 'opcoes') { return; }

    // Desmarcar a última caixa deixaria o voto vazio, que o servidor recusa: espera outra escolha.
    if (!formulario.querySelector('input[name="opcoes"]:checked')) { return; }

    enviar(formulario);
  });

  prepararAutomaticos(document);
})();
