// Preferencias de exibicao do tema Vertical: modo claro/escuro e barra lateral recolhida.
// Ambas sao conveniencia por navegador — nada aqui e autenticacao nem estado de negocio.
(function () {
  'use strict';

  var root = document.documentElement;

  function guardar(chave, valor) {
    try {
      localStorage.setItem(chave, valor);
    } catch (erro) {
      // Armazenamento bloqueado (janela anonima, site data desabilitado): a preferencia
      // vale so para esta pagina. Nao ha o que reportar ao usuario.
    }
  }

  var alternarTema = document.querySelector('[data-sc-theme-toggle]');
  if (alternarTema) {
    alternarTema.addEventListener('click', function () {
      var atual = root.getAttribute('data-bs-theme');
      if (!atual) {
        atual = window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
      }

      var proximo = atual === 'dark' ? 'light' : 'dark';
      root.setAttribute('data-bs-theme', proximo);
      alternarTema.setAttribute('aria-pressed', proximo === 'dark' ? 'true' : 'false');
      guardar('sc-theme', proximo);
    });
  }

  var recolher = document.querySelector('[data-sc-sidebar-toggle]');
  if (recolher) {
    recolher.addEventListener('click', function () {
      var recolhida = root.getAttribute('data-sc-sidebar') === 'collapsed';

      if (recolhida) {
        root.removeAttribute('data-sc-sidebar');
        guardar('sc-sidebar', 'expanded');
      } else {
        root.setAttribute('data-sc-sidebar', 'collapsed');
        guardar('sc-sidebar', 'collapsed');
      }

      recolher.setAttribute('aria-expanded', recolhida ? 'true' : 'false');
    });
  }

  // Em telas estreitas a barra lateral vira gaveta sobre o conteudo.
  var barra = document.getElementById('sc-sidebar');
  var abrir = document.querySelector('[data-sc-sidebar-open]');
  var fundo = null;

  function fechar() {
    if (!barra) {
      return;
    }

    barra.classList.remove('is-open');

    if (abrir) {
      abrir.setAttribute('aria-expanded', 'false');
      abrir.focus();
    }

    if (fundo) {
      fundo.remove();
      fundo = null;
    }
  }

  if (abrir && barra) {
    abrir.addEventListener('click', function () {
      barra.classList.add('is-open');
      abrir.setAttribute('aria-expanded', 'true');

      fundo = document.createElement('div');
      fundo.className = 'sc-backdrop';
      fundo.addEventListener('click', fechar);
      document.body.appendChild(fundo);

      var primeiro = barra.querySelector('a, button');
      if (primeiro) {
        primeiro.focus();
      }
    });

    document.addEventListener('keydown', function (evento) {
      if (evento.key === 'Escape' && barra.classList.contains('is-open')) {
        fechar();
      }
    });
  }

  // O aviso de feedback ja chega visivel do servidor; o JS so agenda o fechamento. Se o
  // bundle do Bootstrap nao carregar, o aviso fica na tela ate a proxima navegacao —
  // preferivel a sumir sem ninguem ler.
  var avisos = document.querySelectorAll('[data-sc-toast]');
  if (window.bootstrap && avisos.length) {
    var semAnimacao = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    Array.prototype.forEach.call(avisos, function (aviso) {
      window.bootstrap.Toast.getOrCreateInstance(aviso, {
        animation: !semAnimacao,
        autohide: true,
        delay: 6000
      }).show();
    });
  }

  // Acao irreversivel: <form data-confirmar="Pergunta?"> pergunta antes de enviar. Sem JS o
  // formulario envia direto — o mesmo de antes deste atributo existir, entao uma falha de
  // script nao trava nada. Delegado no document para valer em formularios de qualquer view.
  // O mesmo atributo num <input type="file"> pergunta so quando ha arquivo escolhido (ex.:
  // substituir o arquivo de um documento); a pergunta do formulario, se houver, vem primeiro.
  document.addEventListener('submit', function (evento) {
    var formulario = evento.target;

    if (!(formulario instanceof HTMLFormElement)) {
      return;
    }

    var pergunta = formulario.getAttribute('data-confirmar');

    if (pergunta && !window.confirm(pergunta)) {
      evento.preventDefault();
      return;
    }

    var campos = formulario.querySelectorAll('input[type=file][data-confirmar]');

    for (var i = 0; i < campos.length; i++) {
      if (campos[i].files && campos[i].files.length > 0 && !window.confirm(campos[i].getAttribute('data-confirmar'))) {
        evento.preventDefault();
        return;
      }
    }
  });

  // Campo com mascara (<input data-mascara="99/99/9999">): enquanto a pessoa digita, so os digitos
  // contam e os separadores entram sozinhos ("26112030" vira "26/11/2030"). O servidor gera a
  // mascara a partir da cultura configurada. Apagar nao reformata, para cada Backspace tirar um
  // caractere so; editar no meio do texto tambem nao. Sem JS o campo aceita o texto como veio.
  function mascarar(mascara, valor) {
    var digitos = valor.replace(/\D/g, '');
    var saida = '';
    var i = 0;
    var k = 0;
    for (; k < mascara.length && i < digitos.length; k++) {
      saida += mascara.charAt(k) === '9' ? digitos.charAt(i++) : mascara.charAt(k);
    }
    // Grupo completo: o separador seguinte ja aparece.
    while (k < mascara.length && mascara.charAt(k) !== '9' && digitos.length > 0) {
      saida += mascara.charAt(k++);
    }
    return saida;
  }

  document.addEventListener('input', function (evento) {
    var campo = evento.target;
    var mascara = campo && campo.getAttribute && campo.getAttribute('data-mascara');
    if (!mascara || campo.selectionStart !== campo.value.length) { return; }
    if (typeof evento.inputType === 'string' && evento.inputType.indexOf('delete') === 0) { return; }

    var formatado = mascarar(mascara, campo.value);
    if (formatado !== campo.value) { campo.value = formatado; }
  });

  // Calendario nos campos de data (<input data-mascara data-formato="dd/MM/yyyy">): um botao ao lado
  // abre o seletor de data do proprio navegador, e a data escolhida volta para o campo no padrao da
  // intranet (data-formato vem da cultura configurada). Digitar continua valendo. Navegador sem
  // seletor nativo, ou sem JavaScript, fica so com o campo de texto.
  function posicoes(formato) {
    return {
      d: formato.indexOf('dd'), m: formato.indexOf('MM'), a: formato.indexOf('yyyy'),
      h: formato.indexOf('HH'), mi: formato.indexOf('mm')
    };
  }

  function dois(numero) { return (numero < 10 ? '0' : '') + numero; }

  // Texto do campo -> valor do seletor nativo (aaaa-mm-dd ou aaaa-mm-ddThh:mm); vazio se nao der.
  function paraNativo(texto, formato, comHora) {
    if (!texto || texto.length !== formato.length) { return ''; }
    var p = posicoes(formato);
    var data = texto.substr(p.a, 4) + '-' + texto.substr(p.m, 2) + '-' + texto.substr(p.d, 2);
    if (!/^\d{4}-\d{2}-\d{2}$/.test(data)) { return ''; }
    if (!comHora) { return data; }
    var hora = texto.substr(p.h, 2) + ':' + texto.substr(p.mi, 2);
    return /^\d{2}:\d{2}$/.test(hora) ? data + 'T' + hora : '';
  }

  // Valor do seletor nativo -> texto no padrao da intranet.
  function doNativo(valor, formato) {
    var achado = /^(\d{4})-(\d{2})-(\d{2})(?:T(\d{2}):(\d{2}))?/.exec(valor);
    if (!achado) { return null; }
    return formato
      .replace('yyyy', achado[1]).replace('MM', achado[2]).replace('dd', achado[3])
      .replace('HH', achado[4] || '00').replace('mm', achado[5] || '00');
  }

  function adicionarCalendario(campo) {
    var formato = campo.getAttribute('data-formato');
    if (!formato || campo.getAttribute('data-calendario-pronto')) { return; }

    var comHora = formato.indexOf('HH') >= 0;
    var tipo = comHora ? 'datetime-local' : 'date';
    var nativo = document.createElement('input');
    nativo.type = tipo;
    // Navegador que nao conhece o tipo devolve "text": sem seletor, sem botao.
    if (nativo.type !== tipo || typeof nativo.showPicker !== 'function') { return; }

    campo.setAttribute('data-calendario-pronto', 'true');
    nativo.className = 'sc-calendario__nativo';
    nativo.tabIndex = -1;
    nativo.setAttribute('aria-hidden', 'true');

    var botao = document.createElement('button');
    botao.type = 'button';
    botao.className = 'btn btn-outline-secondary sc-calendario__botao';
    botao.setAttribute('aria-label', comHora ? 'Escolher data e hora no calendário' : 'Escolher data no calendário');
    botao.title = 'Abrir calendário';
    var icone = document.createElement('i');
    icone.className = 'bi bi-calendar3';
    icone.setAttribute('aria-hidden', 'true');
    botao.appendChild(icone);

    // Campo que ja esta num grupo (ex.: campo + botao "Mudar prazo") ganha o botao dentro do grupo;
    // os outros ganham um grupo proprio.
    var grupo = campo.parentNode;
    if (!grupo.classList || !grupo.classList.contains('input-group')) {
      grupo = document.createElement('div');
      grupo.className = 'input-group';
      campo.parentNode.insertBefore(grupo, campo);
      grupo.appendChild(campo);
    }
    grupo.classList.add('sc-calendario');
    if (campo.nextSibling) { grupo.insertBefore(botao, campo.nextSibling); } else { grupo.appendChild(botao); }
    grupo.appendChild(nativo);

    botao.addEventListener('click', function () {
      nativo.value = paraNativo(campo.value, formato, comHora);
      try { nativo.showPicker(); } catch (erro) { nativo.focus(); }
    });

    nativo.addEventListener('change', function () {
      var texto = doNativo(nativo.value, formato);
      if (texto === null) { return; }
      campo.value = texto;
      campo.dispatchEvent(new Event('change', { bubbles: true }));
      campo.focus();
    });
  }

  Array.prototype.forEach.call(document.querySelectorAll('input[data-mascara][data-formato]'), adicionarCalendario);
})();
