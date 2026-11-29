const API_FALLBACK_DEV = 'https://localhost:7243/';
const AUTH_TOKEN_KEY = 'barbershop-token';

const TIPO_RETORNO_API = Object.freeze({
    SUCESSO: 1,
    AVISO: 2,
    ERRO: 3
});

async function Get(url, options = {}) {
    return new Promise((resolve, reject) => {
        const xhr = $.ajax({
            type: 'GET',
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

async function Post(url, data) {
    const temBody = data !== undefined && data !== null;
    return new Promise((resolve, reject) => {
        $.ajax({
            type: 'POST',
            url: ResolveUrl(url),
            data: temBody ? JSON.stringify(data) : undefined,
            contentType: temBody ? 'application/json; charset=utf-8' : undefined,
            processData: false,
            headers: _GetAuthHeader(),
            success: function (response) {
                _AtualizarTokenSePresente(response);
                resolve(response);
            },
            error: function (response) {
                _OnError(response, reject, url);
            }
        });
    });
}

async function PostFile(url, formData) {
    return new Promise((resolve, reject) => {
        $.ajax({
            type: 'POST',
            url: ResolveUrl(url),
            data: formData,
            processData: false,
            contentType: false,
            headers: _GetAuthHeader(),
            success: function (response) {
                _AtualizarTokenSePresente(response);
                resolve(response);
            },
            error: function (response) {
                _OnError(response, reject, url);
            }
        });
    });
}

async function Delete(url) {
    return new Promise((resolve, reject) => {
        $.ajax({
            type: 'DELETE',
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

function getAuthToken() {
    try {
        return sessionStorage.getItem(AUTH_TOKEN_KEY) || null;
    } catch {
        return null;
    }
}

function salvarAuthToken(token) {
    if (!token) {
        return;
    }
    try {
        sessionStorage.setItem(AUTH_TOKEN_KEY, token);
    } catch { /* ignora */ }
}

function limparAuthToken() {
    try {
        sessionStorage.removeItem(AUTH_TOKEN_KEY);
    } catch { /* ignora */ }
    if (typeof DeleteCookie === 'function') {
        DeleteCookie('CP-Token');
    }
}

function extrairDadosRetorno(response) {
    if (response && typeof response === 'object' && 'tipo' in response && 'dados' in response) {
        return response.dados;
    }
    return response;
}

function _AtualizarTokenSePresente(response) {
    const token = response?.dados?.token || response?.token;
    if (token) {
        salvarAuthToken(token);
    }
}

function _GetAuthHeader() {
    const token = getAuthToken();
    return token ? { 'Authorization': 'Bearer ' + token } : {};
}

function extrairRetornoErro(erro, fallback = 'Ocorreu um erro. Tente novamente.') {
    if (!erro) {
        return { tipo: TIPO_RETORNO_API.ERRO, mensagem: fallback };
    }

    if (typeof erro === 'string') {
        return { tipo: TIPO_RETORNO_API.ERRO, mensagem: erro };
    }

    let payload = erro.responseJSON;
    if (!payload && erro.responseText) {
        try {
            payload = JSON.parse(erro.responseText);
        } catch {
            if (erro.responseText.length < 300) {
                return { tipo: TIPO_RETORNO_API.ERRO, mensagem: erro.responseText };
            }
        }
    }

    if (payload && typeof payload === 'object') {
        const tipo = Number(payload.tipo) || (erro.status === 400 || erro.status === 409 || erro.status === 429
            ? TIPO_RETORNO_API.AVISO
            : TIPO_RETORNO_API.ERRO);
        const mensagem = payload.mensagem || payload.title || fallback;
        return { tipo, mensagem };
    }

    if (typeof payload === 'string') {
        return {
            tipo: erro.status === 400 ? TIPO_RETORNO_API.AVISO : TIPO_RETORNO_API.ERRO,
            mensagem: payload
        };
    }

    if (erro.status === 0) {
        return {
            tipo: TIPO_RETORNO_API.ERRO,
            mensagem: 'Não foi possível conectar ao servidor. Verifique sua conexão.'
        };
    }

    return { tipo: TIPO_RETORNO_API.ERRO, mensagem: fallback };
}

function extrairMensagemErro(erro, fallback = 'Ocorreu um erro. Tente novamente.') {
    return extrairRetornoErro(erro, fallback).mensagem;
}

function _OnError(response, reject, url) {
    const ehLogin = Boolean(url && url.includes('Logar'));

    if (response.status === 401 && !ehLogin) {
        if (typeof limparSessaoUsuario === 'function') {
            limparSessaoUsuario();
        } else {
            limparAuthToken();
        }
        window.dispatchEvent(new Event('auth-changed'));
    }

    reject(response);
}
