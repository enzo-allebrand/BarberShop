async function Servicos_ListarAtivos() {
    return extrairDadosRetorno(await Get('Servicos/ListarAtivos'));
}

async function Servicos_ListarTodos() {
    return extrairDadosRetorno(await Get('Servicos/ListarTodos'));
}

async function Servicos_Incluir(payload) {
    return Post('Servicos/Incluir', payload);
}

async function Servicos_AlterarStatus(id, ativo) {
    return Post(`Servicos/AlterarStatus?id=${encodeURIComponent(id)}&ativo=${encodeURIComponent(ativo)}`);
}
