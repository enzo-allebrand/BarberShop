async function Usuarios_Cadastrar(payload) {
    return Post('Usuarios/Cadastrar', payload);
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

// Foto (base64) de um cliente para o painel do administrador; '' quando não tem.
async function Usuarios_ObterFotoPerfil(usuarioId) {
    const dados = extrairDadosRetorno(await Get(`Usuarios/FotoPerfil/${encodeURIComponent(usuarioId)}`));
    return dados?.url || '';
}
