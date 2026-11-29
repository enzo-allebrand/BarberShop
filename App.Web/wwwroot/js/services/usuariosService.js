async function Usuarios_Cadastrar(payload) {
    return Post('Usuarios/Cadastrar', payload);
}

async function Usuarios_Logar(payload) {
    return extrairDadosRetorno(await Post('Usuarios/Logar', payload));
}

async function Usuarios_LogarAdmin(payload) {
    return extrairDadosRetorno(await Post('Usuarios/LogarAdmin', payload));
}

async function Usuarios_Me() {
    return extrairDadosRetorno(await Get('Usuarios/Me'));
}

async function Usuarios_Editar(payload) {
    return Post('Usuarios/Editar', payload);
}

async function Usuarios_UploadFotoPerfil(formData) {
    return PostFile('Usuarios/UploadFotoPerfil', formData);
}
