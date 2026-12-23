// { pendentes, agendaDoDia } já filtrados no servidor. data = "aaaa-mm-dd".
async function Agendamentos_ObterPainel(data) {
    return extrairDadosRetorno(await Get(`Agendamentos/Painel?data=${encodeURIComponent(data)}`));
}

async function Agendamentos_ListarHorariosDisponiveis(data, servicoId, funcionarioId, options = {}) {
    return extrairDadosRetorno(
        await Get(
            `Agendamentos/ListarHorariosDisponiveis?data=${encodeURIComponent(data)}&servicoId=${encodeURIComponent(servicoId)}&funcionarioId=${encodeURIComponent(funcionarioId)}`,
            options
        )
    );
}

async function Agendamentos_ObterDashboard(funcionarioId) {
    const query = funcionarioId ? `?funcionarioId=${encodeURIComponent(funcionarioId)}` : '';
    return extrairDadosRetorno(await Get(`Agendamentos/DashboardUltimos7Dias${query}`));
}

// Resposta: RetornoApi com o resumo da solicitação em data (AgendamentoSolicitadoDTO).
async function Agendamentos_Incluir(payload) {
    return Post('Agendamentos/Incluir', payload);
}

async function Agendamentos_IncluirManual(payload) {
    return Post('Agendamentos/IncluirManual', payload);
}

async function Agendamentos_AprovarSolicitacao(id) {
    return Post(`Agendamentos/AprovarSolicitacao?id=${encodeURIComponent(id)}`);
}

async function Agendamentos_Cancelar(id) {
    return Post(`Agendamentos/Cancelar?id=${encodeURIComponent(id)}`);
}
