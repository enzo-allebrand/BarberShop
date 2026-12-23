let servicos = [];
let funcionarios = [];
let servicoSelecionadoId = null;
let funcionarioSelecionadoId = null;
let horarioSelecionado = null;
let calendarioInstancia = null;
let datasBloqueadas = [];
let diasFuncionamento = 2;
let horariosAbortController = null;

$(document).ready(async function () {
    applyPhoneMask('#numeroTelefoneCliente');
    preencherDadosUsuarioSeLogado();
    atualizarResumo();

    await carregarParametrosAgendamento();
    inicializarCalendario();
    await Promise.all([carregarServicos(), carregarFuncionarios()]);
    configurarEventos();
    preencherDataPadrao();
    await atualizarHorarios();
});

function preencherDadosUsuarioSeLogado() {
    const usuario = getUsuarioLogado();
    if (!usuario) return;

    if (usuario.nome && !$('#nomeCliente').val()) {
        $('#nomeCliente').val(usuario.nome);
    }
    if (usuario.numeroTelefone && !$('#numeroTelefoneCliente').val()) {
        $('#numeroTelefoneCliente').val(formatPhoneBr(usuario.numeroTelefone));
    }
}

function configurarEventos() {
    $('#dataAgendamento').on('change', async function () {
        $('#dataAgendamentoExibicao').val(formatDateBr($(this).val()));
        await atualizarHorarios();
    });

    $('#agendamentoForm').on('submit', async function (event) {
        event.preventDefault();
        await confirmarAgendamento();
    });

    $('#nomeCliente, #numeroTelefoneCliente').on('input', atualizarResumo);
    $('#btnNovoAgendamento').on('click', novoAgendamento);
}

function montarRegrasBloqueioCalendario() {
    const regras = [...datasBloqueadas];

    if (diasFuncionamento === 1) {
        regras.push(date => date.getDay() === 0 || date.getDay() === 6);
    } else if (diasFuncionamento === 2) {
        regras.push(date => date.getDay() === 0);
    }

    return regras;
}

function inicializarCalendario() {
    if (!window.flatpickr) {
        return;
    }

    calendarioInstancia = flatpickr('#calendarioAgendamento', {
        locale: 'pt',
        dateFormat: 'Y-m-d',
        inline: true,
        defaultDate: new Date(),
        minDate: 'today',
        disable: montarRegrasBloqueioCalendario(),
        onChange: function (selectedDates) {
            const selecionada = selectedDates?.[0] ?? null;
            if (!selecionada) return;

            $('#dataAgendamento').val(formatDateIso(selecionada)).trigger('change');
        }
    });
}

function preencherDataPadrao() {
    const hoje = new Date();
    const valor = formatDateIso(hoje);

    $('#dataAgendamento').val(valor);
    $('#dataAgendamentoExibicao').val(formatDateBr(valor));
    calendarioInstancia?.setDate(hoje, false);
}

async function carregarParametrosAgendamento() {
    if (typeof Parametros_Obter !== 'function') {
        return;
    }

    try {
        const parametros = await Parametros_Obter();
        datasBloqueadas = (parametros.datasFolgaFeriado || []).map(x => String(x).slice(0, 10));
        diasFuncionamento = Number(parametros.diasFuncionamento ?? 2);
    } catch {
        datasBloqueadas = [];
        diasFuncionamento = 2;
    }
}

async function carregarServicos() {
    try {
        servicos = await Servicos_ListarAtivos();
        const container = $('#servicosContainer');
        container.empty();

        if (!servicos || servicos.length === 0) {
            container.append('<p class="text-muted mb-0">Nenhum serviço disponível no momento.</p>');
            return;
        }

        servicos.forEach(function (servico) {
            const id = servico.id;
            const nome = escapeHtml(servico.nome);
            const duracaoMin = formatDurationMinutes(servico.duracao);
            const valor = formatCurrencyBr(servico.valor);

            container.append(`
                <label class="servico-card" for="servico-${id}">
                    <input type="radio" id="servico-${id}" name="servicoId" value="${id}" required />
                    <span class="servico-card__titulo">${nome}</span>
                    <span class="servico-card__info">${duracaoMin} min &middot; ${valor}</span>
                </label>
            `);
        });

        $('input[name="servicoId"]').on('change', async function () {
            servicoSelecionadoId = Number($(this).val());
            $('#servicosContainer .servico-card').removeClass('active');
            $(this).closest('.servico-card').addClass('active');
            atualizarResumo();
            await atualizarHorarios();
        });
    } catch (erro) {
        console.error(erro);
        $('#servicosContainer').html('<p class="text-danger mb-0">Erro ao carregar serviços.</p>');
    }
}

async function carregarFuncionarios() {
    try {
        funcionarios = await Funcionarios_ListarAtivos();
        const container = $('#funcionariosContainer');
        container.empty();

        if (!funcionarios || funcionarios.length === 0) {
            container.append('<p class="text-muted mb-0">Nenhum profissional disponível no momento.</p>');
            return;
        }

        funcionarios.forEach(function (funcionario) {
            const id = funcionario.id;
            const nome = escapeHtml(funcionario.nome);

            container.append(`
                <label class="servico-card servico-card--funcionario" for="funcionario-${id}">
                    <input type="radio" id="funcionario-${id}" name="funcionarioId" value="${id}" required />
                    ${renderAvatarHtml(funcionario.fotoPerfil, funcionario.nome, 42)}
                    <span class="servico-card__titulo">${nome}</span>
                </label>
            `);
        });

        $('input[name="funcionarioId"]').on('change', async function () {
            funcionarioSelecionadoId = Number($(this).val());
            $('#funcionariosContainer .servico-card').removeClass('active');
            $(this).closest('.servico-card').addClass('active');
            aplicarAgendaDoProfissional();
            atualizarResumo();
            await atualizarHorarios();
        });
    } catch (erro) {
        console.error(erro);
        $('#funcionariosContainer').html('<p class="text-danger mb-0">Erro ao carregar profissionais.</p>');
    }
}

async function atualizarHorarios() {
    const dataSelecionada = $('#dataAgendamento').val();
    const container = $('#horariosContainer');

    horarioSelecionado = null;
    $('#horarioSelecionado').val('');
    atualizarResumo();

    if (!servicoSelecionadoId || !funcionarioSelecionadoId || !dataSelecionada) {
        container.html('<p class="text-muted mb-0">Selecione serviço, profissional e data para exibir horários.</p>');
        return;
    }

    if (horariosAbortController) {
        horariosAbortController.abort();
    }
    horariosAbortController = new AbortController();

    container.html('<p class="text-muted mb-0">Consultando horários...</p>');

    try {
        const horarios = await Agendamentos_ListarHorariosDisponiveis(
            dataSelecionada,
            servicoSelecionadoId,
            funcionarioSelecionadoId,
            { signal: horariosAbortController.signal }
        );

        const hoje = new Date();
        const dataHojeStr = formatDateIso(hoje);
        const horaAtualStr = hoje.toTimeString().slice(0, 5);

        const horariosValidosCliente = (horarios || []).filter(h => {
            if (dataSelecionada === dataHojeStr) {
                return h >= horaAtualStr;
            }
            return true;
        });

        container.empty();

        if (horariosValidosCliente.length === 0) {
            container.html('<p class="text-muted mb-0">Não há horários disponíveis para este dia.</p>');
            return;
        }

        horariosValidosCliente.forEach(function (horario) {
            container.append(`
                <button type="button" class="btn btn-outline-theme horario-btn" data-horario="${escapeHtml(horario)}">
                    ${escapeHtml(horario)}
                </button>
            `);
        });

        $('.horario-btn').off('click').on('click', function () {
            $('.horario-btn').removeClass('active');
            $(this).addClass('active');
            horarioSelecionado = $(this).data('horario');
            $('#horarioSelecionado').val(horarioSelecionado);
            atualizarResumo();
        });
    } catch (erro) {
        if (erro && erro.statusText === 'abort') return;
        console.error(erro);
        container.html('<p class="text-danger mb-0">Erro ao consultar horários.</p>');
    }
}

/* ===== Agenda aberta do profissional ===== */

// Calendário só até o último dia liberado do profissional escolhido, com o aviso de quando abre a próxima leva.
function aplicarAgendaDoProfissional() {
    const funcionario = funcionarios.find(x => Number(x.id) === Number(funcionarioSelecionadoId));
    const agenda = funcionario?.agenda;
    const aviso = textoSituacaoAgenda(agenda, funcionario?.nome);
    const limite = agenda?.abertaAte ? String(agenda.abertaAte).slice(0, 10) : null;

    $('#avisoAgenda').text(aviso).toggleClass('d-none', !aviso);
    calendarioInstancia?.set('maxDate', limite);

    // Data escolhida antes ficou fora da agenda deste profissional: volta para hoje.
    const dataAtual = $('#dataAgendamento').val();
    if (limite && dataAtual && dataAtual > limite) {
        preencherDataPadrao();
    }
}

/* ===== Resumo, confirmação e tela de sucesso ===== */

// "2026-12-26" -> "sexta-feira, 26 de dezembro"
function formatarDataPorExtenso(iso) {
    if (!iso) return '';
    const data = new Date(`${String(iso).slice(0, 10)}T00:00:00`);
    return Number.isNaN(data.getTime())
        ? formatDateBr(iso)
        : data.toLocaleDateString('pt-BR', { weekday: 'long', day: '2-digit', month: 'long' });
}

// Itens do resumo a partir do que está escolhido na tela (null = ainda não escolhido).
function itensResumoAtual() {
    const servico = servicos.find(x => Number(x.id) === Number(servicoSelecionadoId));
    const funcionario = funcionarios.find(x => Number(x.id) === Number(funcionarioSelecionadoId));
    const data = $('#dataAgendamento').val();
    const telefone = $('#numeroTelefoneCliente').val().trim();

    return [
        { rotulo: 'Serviço', valor: servico ? `${servico.nome} · ${formatDurationMinutes(servico.duracao)} min` : null },
        { rotulo: 'Profissional', valor: funcionario ? funcionario.nome : null },
        { rotulo: 'Dia', valor: data ? formatarDataPorExtenso(data) : null },
        { rotulo: 'Horário', valor: horarioSelecionado || null },
        { rotulo: 'Valor', valor: servico ? formatCurrencyBr(servico.valor) : null, destaque: true },
        { rotulo: 'Nome', valor: $('#nomeCliente').val().trim() || null },
        { rotulo: 'WhatsApp', valor: telefone ? (formatPhoneBr(telefone) || telefone) : null }
    ];
}

function htmlResumo(itens) {
    return itens.map(item => `
        <div class="resumo-lista__item${item.destaque ? ' resumo-lista__item--destaque' : ''}">
            <dt>${escapeHtml(item.rotulo)}</dt>
            <dd class="${item.valor ? '' : 'text-muted'}">${escapeHtml(item.valor || 'A escolher')}</dd>
        </div>`).join('');
}

function atualizarResumo() {
    const itens = itensResumoAtual();
    const preenchidos = itens.filter(x => x.valor).length;
    $('#resumoLista').html(htmlResumo(itens));
    $('#resumoProgresso').text(preenchidos === itens.length ? 'Tudo pronto' : `${preenchidos} de ${itens.length}`);
}

async function confirmarAgendamento() {
    const $btnConfirmar = $('#btnConfirmarAgendamento');

    if ($btnConfirmar.prop('disabled')) {
        return;
    }

    const horarioVal = $('#horarioSelecionado').val();
    const payload = {
        nomeCliente: $('#nomeCliente').val().trim(),
        numeroTelefoneCliente: $('#numeroTelefoneCliente').val().trim(),
        servicoId: servicoSelecionadoId,
        funcionarioId: funcionarioSelecionadoId,
        dataAgendamento: $('#dataAgendamento').val(),
        horarioAgendamento: horarioVal && horarioVal.length === 5 ? `${horarioVal}:00` : horarioVal,
        observacao: $('#observacao').val().trim() || null
    };

    const faltando = itensResumoAtual().filter(x => !x.valor).map(x => x.rotulo.toLowerCase());
    if (faltando.length > 0) {
        await alertaAviso(`Falta escolher: ${faltando.join(', ')}.`);
        return;
    }

    // Revisão antes de enviar: o cliente confere tudo numa tela só.
    if (!await confirmarResumo(payload.observacao)) {
        return;
    }

    try {
        $btnConfirmar.prop('disabled', true).text('Enviando...');
        const resposta = await Agendamentos_Incluir(payload);
        mostrarSucesso(extrairDadosRetorno(resposta), payload);
    } catch (erro) {
        await alertaRetornoErro(erro, 'Não foi possível enviar sua solicitação. Tente novamente.');
        await atualizarHorarios();
    } finally {
        $btnConfirmar.prop('disabled', false).text('Revisar e enviar');
    }
}

async function confirmarResumo(observacao) {
    const itens = itensResumoAtual();
    if (observacao) {
        itens.push({ rotulo: 'Observação', valor: observacao });
    }

    if (!window.Swal) {
        return window.confirm('Confirma o envio da solicitação de agendamento?');
    }

    const resultado = await Swal.fire({
        title: 'Confira sua solicitação',
        html: `<dl class="resumo-lista resumo-lista--confirmacao">${htmlResumo(itens)}</dl>
               <p class="resumo-confirmacao__aviso">A barbearia confirma o horário pelo WhatsApp informado.</p>`,
        showCancelButton: true,
        confirmButtonText: 'Confirmar e enviar',
        cancelButtonText: 'Voltar e editar',
        reverseButtons: true,
        focusConfirm: true,
        customClass: { popup: 'barber-swal' }
    });

    return Boolean(resultado.isConfirmed);
}

// Tela de sucesso com o que o servidor gravou (fonte da verdade), não com o que estava no formulário.
function mostrarSucesso(resumo, payload) {
    const telefone = resumo?.telefoneCliente || payload.numeroTelefoneCliente;
    const itens = [
        { rotulo: 'Serviço', valor: `${resumo.servico} · ${formatDurationMinutes(resumo.duracao)} min` },
        { rotulo: 'Profissional', valor: resumo.profissional || '-' },
        { rotulo: 'Dia', valor: formatarDataPorExtenso(resumo.dataAgendamento) },
        { rotulo: 'Horário', valor: formatTimeValue(resumo.horarioAgendamento) },
        { rotulo: 'Valor', valor: formatCurrencyBr(resumo.valor), destaque: true },
        { rotulo: 'Nome', valor: resumo.nomeCliente }
    ];
    if (resumo.observacao) {
        itens.push({ rotulo: 'Observação', valor: resumo.observacao });
    }

    $('#sucessoProtocolo').text(`#${resumo.id}`);
    $('#sucessoTelefone').text(formatPhoneBr(telefone) || telefone);
    $('#sucessoResumo').html(htmlResumo(itens));

    $('#agendamentoForm').attr('hidden', true);
    $('#agendamentoSucesso').removeAttr('hidden');
    window.scrollTo({ top: 0, behavior: 'smooth' });
    $('#agendamentoSucesso').trigger('focus');
}

function novoAgendamento() {
    $('#agendamentoForm')[0].reset();
    $('#horariosContainer').html('<p class="text-muted mb-0">Selecione serviço, profissional e data para exibir horários.</p>');
    $('.servico-card').removeClass('active');
    servicoSelecionadoId = null;
    funcionarioSelecionadoId = null;
    horarioSelecionado = null;
    preencherDataPadrao();
    aplicarAgendaDoProfissional();
    preencherDadosUsuarioSeLogado();
    atualizarResumo();

    $('#agendamentoSucesso').attr('hidden', true);
    $('#agendamentoForm').removeAttr('hidden');
    window.scrollTo({ top: 0, behavior: 'smooth' });
}
