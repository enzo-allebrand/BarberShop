async function Funcionarios_Listar() {
    return extrairDadosRetorno(await Get('Funcionarios/Listar'));
}

async function Funcionarios_ListarAtivos() {
    return extrairDadosRetorno(await Get('Funcionarios/ListarAtivos'));
}

async function Funcionarios_Cadastrar(payload) {
    return Post('Funcionarios/Cadastrar', payload);
}

async function Funcionarios_ConfigurarAgenda(payload) {
    return Post('Funcionarios/ConfigurarAgenda', payload);
}

// Prévia da regra (sem gravar): { descricao, abertaAte, proximaAbertura }.
async function Funcionarios_SimularAgenda(payload) {
    return extrairDadosRetorno(await Post('Funcionarios/SimularAgenda', payload));
}

async function Funcionarios_AlterarStatus(id, ativo) {
    return Post(`Funcionarios/AlterarStatus?id=${encodeURIComponent(id)}&ativo=${encodeURIComponent(ativo)}`);
}
