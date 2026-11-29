$(document).ready(async function () {
    await carregarHomeCompleta();
});

async function carregarHomeCompleta() {
    const servicosContainer = $('#homeServicosGrid');
    const equipeContainer = $('#homeEquipeGrid');
    const horariosContainer = $('#homeHorariosGrid');

    await carregarInfoGrid();

    let servicos;
    try {
        servicos = await Servicos_ListarAtivos();
        renderizarServicosHome(servicosContainer, servicos || []);
    } catch {
        servicosContainer.html('<p class="text-danger">Erro ao carregar serviços.</p>');
        equipeContainer.html('<p class="text-danger">Erro ao carregar equipe.</p>');
        horariosContainer.html('<p class="text-muted">Não foi possível carregar a disponibilidade.</p>');
        return;
    }

    let funcionarios;
    try {
        funcionarios = await Funcionarios_ListarAtivos();
        renderizarEquipeHome(equipeContainer, funcionarios || []);
    } catch {
        funcionarios = [];
        equipeContainer.html('<p class="text-danger">Erro ao carregar equipe.</p>');
    }

    if (!servicos || servicos.length === 0) {
        horariosContainer.html('<p class="text-muted">Cadastre serviços para exibir horários disponíveis.</p>');
        return;
    }

    if (!funcionarios || funcionarios.length === 0) {
        horariosContainer.html('<p class="text-muted">Nenhum horário disponível no momento.</p>');
        return;
    }

    await carregarDisponibilidadeSemanal(horariosContainer, servicos[0].id, funcionarios[0].id);
}

async function carregarInfoGrid() {
    try {
        const p = await Parametros_Obter();

        const abertura = formatTimeValue(p.horarioAbertura);
        const fechamento = formatTimeValue(p.horarioFechamento);
        const diasLabel = formatarDiasFuncionamento(p.diasFuncionamento);
        $('#infoHorarios').text(`${diasLabel}: ${abertura} às ${fechamento}`);

        $('#infoLocalizacao').text(p.localizacao || 'Localização não informada.');

        const telPrincipal = p.telefonePrincipal ? (formatPhoneBr(p.telefonePrincipal) || p.telefonePrincipal) : 'Não informado';
        const telSecundario = p.telefoneSecundario ? (formatPhoneBr(p.telefoneSecundario) || p.telefoneSecundario) : '';
        $('#infoContato').html(
            escapeHtml(telPrincipal) + (telSecundario ? `<br />${escapeHtml(telSecundario)}` : '')
        );
    } catch { /* ignora */ }
}

async function carregarDisponibilidadeSemanal(container, servicoId, funcionarioId) {
    const hoje = new Date();
    hoje.setHours(0, 0, 0, 0);

    const inicioSemana = getStartOfWeekMonday(new Date());
    const dias = Array.from({ length: 7 }, (_, i) => addDays(inicioSemana, i));

    const diasFuturos = dias.filter(dia => {
        const d = new Date(dia);
        d.setHours(0, 0, 0, 0);
        return d >= hoje;
    });

    const consultas = diasFuturos.map(async function (dia) {
        const iso = formatDateIso(dia);
        try {
            const horarios = await Agendamentos_ListarHorariosDisponiveis(iso, servicoId, funcionarioId);
            return { dia, horarios: horarios || [] };
        } catch {
            return { dia, horarios: [] };
        }
    });

    const disponibilidade = await Promise.all(consultas);
    renderizarDisponibilidadeHome(container, disponibilidade);
}

function renderizarServicosHome(container, servicos) {
    container.empty();

    if (servicos.length === 0) {
        container.html('<p class="text-muted">Nenhum serviço disponível no momento.</p>');
        return;
    }

    servicos.forEach(function (servico) {
        const nome = escapeHtml(servico.nome);
        const duracaoMin = formatDurationMinutes(servico.duracao);
        const valor = formatCurrencyBr(servico.valor);
        const descricao = servico.descricao ? `<p class="small text-muted mb-2">${escapeHtml(servico.descricao)}</p>` : '';

        container.append(`
            <article class="soft-card servico-home-card">
                <h3>${nome}</h3>
                ${descricao}
                <p class="servico-meta">${duracaoMin} min</p>
                <strong>${valor}</strong>
            </article>
        `);
    });
}

function renderizarEquipeHome(container, funcionarios) {
    container.empty();

    if (funcionarios.length === 0) {
        container.html('<p class="text-muted">Nenhum profissional disponível no momento.</p>');
        return;
    }

    funcionarios.forEach(function (funcionario) {
        const nome = escapeHtml(funcionario.nome);

        container.append(`
            <article class="soft-card servico-home-card text-center">
                ${renderAvatarHtml(funcionario.fotoPerfil, funcionario.nome, 74, 'mb-2')}
                <h3>${nome}</h3>
            </article>
        `);
    });
}

function renderizarDisponibilidadeHome(container, resultados) {
    container.empty();

    resultados.forEach(function (resultado) {
        const diaSemana = escapeHtml(formatWeekdayPt(resultado.dia));
        const dataBr = escapeHtml(formatDateBrShort(resultado.dia));

        const blocos = resultado.horarios.length > 0
            ? resultado.horarios.slice(0, 8).map(h => `<span>${escapeHtml(h)}</span>`).join('')
            : '<p>Sem horários</p>';

        container.append(`
            <article class="soft-card dia-card">
                <h4>${diaSemana}</h4>
                <p class="dia-card__data">${dataBr}</p>
                <div class="dia-card__slots">${blocos}</div>
            </article>
        `);
    });
}

function formatarDiasFuncionamento(diasFuncionamento) {
    const map = {
        1: 'Segunda a Sexta',
        2: 'Segunda a Sábado',
        3: 'Todos os dias'
    };
    return map[Number(diasFuncionamento)] ?? 'Seg a Sáb';
}
