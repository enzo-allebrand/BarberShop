// O token vem em RetornoApi.token e é salvo pelo requester.js; aqui devolve só os dados do usuário.
async function Login_Logar(payload) {
    return extrairDadosRetorno(await Post('Login/Logar', payload));
}

async function Login_LogarAdmin(payload) {
    return extrairDadosRetorno(await Post('Login/LogarAdmin', payload));
}
