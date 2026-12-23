const API_FALLBACK_DEV = 'https://localhost:7243/';
// Token de sessão no cookie (como no Portal do Servidor): vale em todas as abas e sobrevive a fechar o
// navegador até expirar. A API só lê o header Authorization, nunca o cookie (sem risco de CSRF).
const AUTH_TOKEN_COOKIE = 'BS-Token';
const AUTH_TOKEN_LEGADO = 'barbershop-token';

// Status do RetornoApi ({ status, data, message, token, codigoErro }) devolvido pela API.
const STATUS_RETORNO_API = Object.freeze({
    SUCESSO: 'success',
    AVISO: 'aviso',
    ERRO: 'error',
    ACESSO_NEGADO: 'acesso_negado'
});

async function Get(url, options = {}) {
    return _Requisicao({ type: 'GET' }, url, options);
}

async function Post(url, data) {
    return _Requisicao(_CorpoJson('POST', data), url);
}

async function Put(url, data) {
    return _Requisicao(_CorpoJson('PUT', data), url);
}

async function Delete(url) {
    return _Requisicao({ type: 'DELETE' }, url);
}

async function PostFile(url, formData) {
    return _Requisicao({ type: 'POST', data: formData, processData: false, contentType: false }, url);
}

function _CorpoJson(metodo, data) {
    const temBody = data !== undefined && data !== null;
    return {
        type: metodo,
        data: temBody ? JSON.stringify(data) : undefined,
        contentType: temBody ? 'application/json; charset=utf-8' : undefined,
        processData: false
    };
}

function _Requisicao(configuracao, url, options = {}) {
    return new Promise((resolve, reject) => {
        const xhr = $.ajax({
            ...configuracao,
            url: ResolveUrl(url),
            headers: _GetAuthHeader(),
            success: function (response) {
                _AtualizarTokenSePresente(response);
                resolve(response);
            },
            error: function (response) {
                _OnError(response, reject, url);
            }
        });

        if (options.signal) {
            options.signal.addEventListener('abort', () => xhr.abort());
        }
    });
}

function GetApiAddress() {
    if (window.APP_CONFIG?.apiBase) {
        return window.APP_CONFIG.apiBase.endsWith('/')
            ? window.APP_CONFIG.apiBase
            : window.APP_CONFIG.apiBase + '/';
    }

    if (window.location.hostname === 'localhost' || window.location.hostname === '127.0.0.1') {
        return API_FALLBACK_DEV;
    }

    console.error('[API] APP_CONFIG.apiBase não definido.');
    return '/';
}

function ResolveUrl(url) {
    return url.startsWith('http') ? url : GetApiAddress() + url;
}

/* ===== Token de sessão (cookie BS-Token) ===== */
function getAuthToken() {
    const token = GetCookie(AUTH_TOKEN_COOKIE);
    if (token) {
        return token;
    }

    // Sessão aberta antes da troca para cookie (ficava no sessionStorage): migra uma vez.
    try {
        const legado = sessionStorage.getItem(AUTH_TOKEN_LEGADO);
        if (legado) {
            sessionStorage.removeItem(AUTH_TOKEN_LEGADO);
            salvarAuthToken(legado);
            return legado;
        }
    } catch { /* ignora */ }

    return null;
}

// O cookie expira junto com o token (claim "exp"): a API renova o token a cada resposta, até o teto de 12h.
function salvarAuthToken(token) {
    if (!token) {
        return;
    }
    SetCookie(AUTH_TOKEN_COOKIE, token, _SegundosAteExpirar(token));
}

function limparAuthToken() {
    DeleteCookie(AUTH_TOKEN_COOKIE);
    try {
        sessionStorage.removeItem(AUTH_TOKEN_LEGADO);
    } catch { /* ignora */ }
}

// Só lê o "exp" para a validade do cookie; quem valida o token é a API.
function _SegundosAteExpirar(token) {
    try {
        const payload = JSON.parse(atob(token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')));
        return payload.exp - Math.floor(Date.now() / 1000);
    } catch {
        return undefined;
    }
}

// Login e toda resposta autenticada trazem RetornoApi.token (sessão deslizante): salva antes de a tela receber.
function _AtualizarTokenSePresente(response) {
    if (response?.token) {
        salvarAuthToken(response.token);
    }
}

function _GetAuthHeader() {
    const token = getAuthToken();
    return token ? { 'Authorization': 'Bearer ' + token } : {};
}

/* ===== Leitura do RetornoApi ===== */
function extrairDadosRetorno(response) {
    if (response && typeof response === 'object' && 'status' in response) {
        return response.data;
    }
    return response;
}

// Erro real registrado no LogErro: a resposta traz o código que o usuário informa ao suporte.
function anexarCodigoErro(mensagem, codigoErro) {
    return codigoErro ? `${mensagem} (Código: ${codigoErro})` : mensagem;
}

function _LerPayloadErro(erro) {
    if (erro.responseJSON) {
        return erro.responseJSON;
    }

    if (erro.responseText) {
        try {
            return JSON.parse(erro.responseText);
        } catch {
            return erro.responseText.length < 300 ? erro.responseText : null;
        }
    }

    return null;
}

// Converte a falha de uma requisição em { status, mensagem } para os alertas.
function extrairRetornoErro(erro, fallback = 'Ocorreu um erro. Tente novamente.') {
    if (!erro) {
        return { status: STATUS_RETORNO_API.ERRO, mensagem: fallback };
    }

    if (typeof erro === 'string') {
        return { status: STATUS_RETORNO_API.ERRO, mensagem: erro };
    }

    if (erro.status === 0) {
        return {
            status: STATUS_RETORNO_API.ERRO,
            mensagem: 'Não foi possível conectar ao servidor. Verifique sua conexão.'
        };
    }

    const statusPorHttp = erro.status === 400 || erro.status === 409 || erro.status === 429
        ? STATUS_RETORNO_API.AVISO
        : STATUS_RETORNO_API.ERRO;

    const payload = _LerPayloadErro(erro);

    if (payload && typeof payload === 'object') {
        const status = payload.status || statusPorHttp;
        const mensagem = anexarCodigoErro(payload.message || payload.title || fallback, payload.codigoErro);
        return { status, mensagem };
    }

    if (typeof payload === 'string' && payload) {
        return { status: statusPorHttp, mensagem: payload };
    }

    return { status: STATUS_RETORNO_API.ERRO, mensagem: fallback };
}

function extrairMensagemErro(erro, fallback = 'Ocorreu um erro. Tente novamente.') {
    return extrairRetornoErro(erro, fallback).mensagem;
}

/* ===== Tratamento central de falhas ===== */
function _EhRotaDeLogin(url) {
    return Boolean(url && url.includes('Logar'));
}

function _OnError(response, reject, url) {
    const ehLogin = _EhRotaDeLogin(url);
    const payload = _LerPayloadErro(response);

    // Sessão inválida/expirada: limpa a sessão local; a tela decide o que mostrar.
    if (response.status === 401 && !ehLogin) {
        if (typeof limparSessaoUsuario === 'function') {
            limparSessaoUsuario();
        } else {
            limparAuthToken();
        }
        window.dispatchEvent(new Event('auth-changed'));
    }

    // Perfil sem permissão (403 "acesso_negado"): avisa e volta para o início. A promise fica pendente
    // para a tela não abrir o próprio alerta de erro por cima do aviso (o que cancelaria o redirecionamento).
    if (response.status === 403 && !ehLogin && payload?.status === STATUS_RETORNO_API.ACESSO_NEGADO
        && typeof acessoNaoAutorizado === 'function') {
        acessoNaoAutorizado(payload.message);
        return;
    }

    // Demais falhas (inclusive 429) seguem para a tela, que mostra alertaRetornoErro (aviso ou erro).
    reject(response);
}
