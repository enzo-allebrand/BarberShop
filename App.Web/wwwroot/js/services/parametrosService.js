async function Parametros_Obter() {
    return extrairDadosRetorno(await Get('Parametros/Obter'));
}

async function Parametros_Salvar(payload) {
    return Post('Parametros/Salvar', payload);
}
