async function HorariosFixos_Listar() {
    return extrairDadosRetorno(await Get('HorariosFixos/ListarPorUsuario'));
}

async function HorariosFixos_Incluir(payload) {
    return Post('HorariosFixos/Incluir', payload);
}

async function HorariosFixos_Excluir(id) {
    return Delete(`HorariosFixos/Excluir?id=${encodeURIComponent(id)}`);
}
