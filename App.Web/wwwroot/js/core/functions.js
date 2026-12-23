const THEME_STORAGE_KEY = 'barbershop-theme';

function parseDate(input) {
    if (input instanceof Date) {
        const copia = new Date(input);
        return Number.isNaN(copia.getTime()) ? null : copia;
    }

    if (typeof input === 'string') {
        const valor = input.trim();
        if (/^\d{4}-\d{2}-\d{2}$/.test(valor)) {
            const [ano, mes, dia] = valor.split('-').map(Number);
            const data = new Date(ano, mes - 1, dia, 0, 0, 0, 0);
            return Number.isNaN(data.getTime()) ? null : data;
        }
    }

    const data = new Date(input);
    return Number.isNaN(data.getTime()) ? null : data;
}

function addDays(input, amount) {
    const data = parseDate(input);
    if (!data) {
        return null;
    }
    data.setDate(data.getDate() + Number(amount || 0));

    return data;
}

function getStartOfWeekMonday(input) {
    const data = parseDate(input);
    if (!data) {
        return null;
    }
    const dia = data.getDay();
    data.setDate(data.getDate() + (dia === 0 ? -6 : 1 - dia));
    data.setHours(0, 0, 0, 0);

    return data;
}

function formatDateBrShort(input) {
    const data = parseDate(input);
    if (!data) {
        return '';
    }
    const dia = String(data.getDate()).padStart(2, '0');
    const mes = String(data.getMonth() + 1).padStart(2, '0');
    const ano = String(data.getFullYear()).slice(-2);

    return `${dia}/${mes}/${ano}`;
}

function formatDateBr(input) {
    const data = parseDate(input);
    if (!data) {
        return '';
    }
    const dia = String(data.getDate()).padStart(2, '0');
    const mes = String(data.getMonth() + 1).padStart(2, '0');

    return `${dia}/${mes}/${data.getFullYear()}`;
}

function formatDateIso(input) {
    const data = parseDate(input);
    if (!data) {
        return '';
    }
    const mes = String(data.getMonth() + 1).padStart(2, '0');
    const dia = String(data.getDate()).padStart(2, '0');

    return `${data.getFullYear()}-${mes}-${dia}`;
}

function formatWeekdayPt(input) {
    const data = parseDate(input);
    if (!data) {
        return '';
    }
    const nome = new Intl.DateTimeFormat('pt-BR', { weekday: 'long' }).format(data).replace('-feira', '');

    return nome.charAt(0).toUpperCase() + nome.slice(1);
}

function formatCurrencyBr(valor) {
    return Number(valor || 0).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });
}

function formatTimeValue(valor) {
    if (!valor) {
        return '--:--';
    }

    if (typeof valor === 'string') {
        return valor.slice(0, 5);
    }

    const h = String(valor.hours ?? 0).padStart(2, '0');
    const m = String(valor.minutes ?? 0).padStart(2, '0');

    return `${h}:${m}`;
}

function formatDurationMinutes(value) {
    if (!value) {
        return 0;
    }
    if (typeof value === 'string') {
        const [h, m] = value.split(':').map(Number);
        return (h || 0) * 60 + (m || 0);
    }

    return (value.hours ?? 0) * 60 + (value.minutes ?? 0);
}

function onlyDigits(value) {
    return String(value || '').replace(/\D/g, '');
}

function formatPhoneBr(value) {
    const d = onlyDigits(value).slice(0, 11);
    if (d.length > 10) {
        return d.replace(/(\d{2})(\d{5})(\d{0,4})/, '($1) $2-$3').trim();
    }
    if (d.length > 6) {
        return d.replace(/(\d{2})(\d{4})(\d{0,4})/, '($1) $2-$3').trim();
    }
    if (d.length > 2) {
        return d.replace(/(\d{2})(\d{0,5})/, '($1) $2').trim();
    }
    if (d.length > 0) {
        return d.replace(/(\d{0,2})/, '($1').trim();
    }
    return '';
}

function applyPhoneMask(selector) {
    const $input = $(selector);
    if ($input.length === 0) {
        return;
    }

    $input.on('input', function () {
        $(this).val(formatPhoneBr($(this).val()));
    });
}

function escapeHtml(str) {
    if (str === null || str === undefined) {
        return '';
    }

    return String(str)
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#39;');
}

/* ===== Avatar seguro (proteção contra XSS em data URI) ===== */
function validarBase64Imagem(str) {
    if (typeof str !== 'string') {
        return false;
    }
    const limpo = str.trim();
    return limpo.length >= 16 && /^[A-Za-z0-9+/=\r\n]+$/.test(limpo);
}

function obterDataUriFoto(base64) {
    if (!validarBase64Imagem(base64)) {
        return null;
    }
    const limpo = base64.trim();
    let mime = 'image/jpeg';
    if (limpo.startsWith('iVBOR')) {
        mime = 'image/png';
    } else if (limpo.startsWith('UklGR')) {
        mime = 'image/webp';
    }
    return `data:${mime};base64,${limpo}`;
}

function renderAvatarHtml(fotoPerfil, nome, tamanhoPx = 36, extraClass = '') {
    const dataUri = obterDataUriFoto(fotoPerfil);
    const alt = escapeHtml(nome ? `Foto de ${nome}` : 'Foto de perfil');
    const sizeStyle = `width: ${tamanhoPx}px; height: ${tamanhoPx}px;`;

    if (dataUri) {
        return `<img src="${dataUri}" alt="${alt}" class="avatar-circle ${extraClass}" style="${sizeStyle}" />`;
    }

    const iconSize = Math.max(14, Math.round(tamanhoPx * 0.52));
    return `
        <span class="avatar-circle ${extraClass}" style="${sizeStyle}" aria-hidden="true">
            <svg width="${iconSize}" height="${iconSize}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">
                <path d="M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2"></path>
                <circle cx="12" cy="7" r="4"></circle>
            </svg>
        </span>
    `;
}

/* ===== Abertura da agenda do profissional ===== */

// "2026-12-26T00:00:00" -> "sábado, 26/12" ; com hora: "domingo, 27/12 às 08:00"
function formatarDiaAgenda(iso, comHora = false) {
    if (!iso) return '';
    const data = new Date(String(iso).length <= 10 ? `${iso}T00:00:00` : iso);
    if (Number.isNaN(data.getTime())) return '';
    const dia = data.toLocaleDateString('pt-BR', { weekday: 'long', day: '2-digit', month: '2-digit' });
    return comHora ? `${dia} às ${data.toTimeString().slice(0, 5)}` : dia;
}

// Situação da agenda (SituacaoAgendaDTO) em uma frase para o cliente/admin; '' quando sempre aberta.
function textoSituacaoAgenda(agenda, nomeProfissional) {
    if (!agenda || !agenda.abertaAte) return '';

    const hoje = formatDateIso(new Date());
    const ate = String(agenda.abertaAte).slice(0, 10);
    const quem = nomeProfissional ? `A agenda de ${nomeProfissional}` : 'A agenda';
    const situacao = ate >= hoje
        ? `${quem} está aberta até ${formatarDiaAgenda(ate)}.`
        : `${quem} ainda não foi aberta.`;

    return agenda.proximaAbertura
        ? `${situacao} Os próximos horários abrem ${formatarDiaAgenda(agenda.proximaAbertura, true)}.`
        : situacao;
}

/* ===== Buscas seguidas ===== */

// Filtro trocado antes da busca anterior voltar: as respostas podem chegar fora de ordem e a mais antiga
// sobrescreveria a tela. Uso: const busca = sequencia.proxima(); ...await...; if (!sequencia.ehUltima(busca)) return;
function criarSequenciaBuscas() {
    let ultima = 0;
    return {
        proxima: () => ++ultima,
        ehUltima: numero => numero === ultima
    };
}

/* ===== SweetAlert2 Helpers ===== */
function _swalBase(opcoes) {
    if (!window.Swal) {
        return Promise.resolve({ isConfirmed: true });
    }
    return Swal.fire({
        confirmButtonText: 'OK',
        customClass: {
            popup: 'barber-swal'
        },
        ...opcoes
    });
}

function alertaSucesso(mensagem, titulo = 'Sucesso') {
    return _swalBase({
        icon: 'success',
        title: titulo,
        text: String(mensagem || 'Operação concluída com sucesso.'),
        timer: 2600,
        timerProgressBar: true
    });
}

function alertaErro(mensagem, titulo = 'Ops!') {
    return _swalBase({
        icon: 'error',
        title: titulo,
        text: String(mensagem || 'Não foi possível concluir a operação.')
    });
}

function alertaAviso(mensagem, titulo = 'Atenção') {
    return _swalBase({
        icon: 'warning',
        title: titulo,
        text: String(mensagem || 'Verifique os dados informados.')
    });
}

// Alerta a partir do RetornoApi de sucesso ({ status, message }).
function alertaRetorno(retorno, fallbackSucesso = 'Operação concluída com sucesso.') {
    const status = retorno?.status || STATUS_RETORNO_API.SUCESSO;
    const mensagem = retorno?.message || fallbackSucesso;

    if (status === STATUS_RETORNO_API.AVISO) {
        return alertaAviso(mensagem);
    }

    if (status === STATUS_RETORNO_API.ERRO || status === STATUS_RETORNO_API.ACESSO_NEGADO) {
        return alertaErro(mensagem);
    }

    return alertaSucesso(mensagem);
}

// Alerta a partir da falha da requisição: regra de negócio = aviso; o resto = erro (com o código, se houver).
function alertaRetornoErro(erro, fallback = 'Não foi possível concluir a operação.') {
    const { status, mensagem } = extrairRetornoErro(erro, fallback);
    if (status === STATUS_RETORNO_API.AVISO) {
        return alertaAviso(mensagem);
    }
    return alertaErro(mensagem);
}

// Recusa de permissão devolvida pela API (403 "acesso_negado"): um aviso só e volta para o início.
let _avisoAcessoNegadoAberto = false;

async function acessoNaoAutorizado(motivo) {
    if (_avisoAcessoNegadoAberto) {
        return;
    }

    _avisoAcessoNegadoAberto = true;
    await alertaErro(motivo || 'Você não tem permissão para acessar esta funcionalidade.', 'Acesso não autorizado');
    window.location.href = '/';
}

async function alertaConfirmacao({
    titulo = 'Confirmar ação',
    texto = 'Deseja realmente continuar?',
    textoConfirmar = 'Confirmar',
    textoCancelar = 'Cancelar',
    perigoso = false
} = {}) {
    if (!window.Swal) {
        return window.confirm(texto);
    }

    const result = await Swal.fire({
        icon: perigoso ? 'warning' : 'question',
        title: titulo,
        text: texto,
        showCancelButton: true,
        confirmButtonText: textoConfirmar,
        cancelButtonText: textoCancelar,
        reverseButtons: true,
        customClass: {
            popup: 'barber-swal',
            confirmButton: perigoso ? 'btn btn-danger ms-2' : undefined
        }
    });

    return Boolean(result.isConfirmed);
}

/* ===== Tema Claro / Escuro (Escuro por padrão) ===== */
function getTemaAtual() {
    return document.documentElement.getAttribute('data-theme') === 'light' ? 'light' : 'dark';
}

function aplicarTema(tema) {
    const normalizado = tema === 'light' ? 'light' : 'dark';
    document.documentElement.setAttribute('data-theme', normalizado);
    document.documentElement.setAttribute('data-bs-theme', normalizado);

    try {
        localStorage.setItem(THEME_STORAGE_KEY, normalizado);
    } catch { /* ignora */ }

    atualizarTextoTemaSidebar(normalizado);
    window.dispatchEvent(new CustomEvent('theme-changed', { detail: { theme: normalizado } }));
}

function alternarTema() {
    aplicarTema(getTemaAtual() === 'dark' ? 'light' : 'dark');
}

function atualizarTextoTemaSidebar(tema) {
    const ehEscuro = tema === 'dark';
    $('#sidebarThemeText').text(ehEscuro ? 'Mudar para claro' : 'Mudar para escuro');
    $('#sidebarThemeBadge').text(ehEscuro ? 'Escuro' : 'Claro');
}

/* ===== Sessão do Usuário ===== */
// Dados de exibição do usuário (nome, foto, isAdmin) no localStorage, como o token no cookie: valem em todas
// as abas. Quem autoriza é a API pelo token; isAdmin aqui só decide o que mostrar.
const CHAVE_USUARIO_LOGADO = 'usuario-logado';

function getUsuarioLogado() {
    try {
        const usuario = JSON.parse(localStorage.getItem(CHAVE_USUARIO_LOGADO)
            || sessionStorage.getItem(CHAVE_USUARIO_LOGADO)
            || 'null');
        if (!usuario || !getAuthToken()) {
            return null;
        }
        return usuario;
    } catch {
        return null;
    }
}

function salvarSessaoUsuario(usuario) {
    if (!usuario) {
        return;
    }

    // O token não fica aqui: vem em RetornoApi.token e é salvo pelo requester.js (salvarAuthToken).
    try {
        localStorage.setItem(CHAVE_USUARIO_LOGADO, JSON.stringify(usuario));
        sessionStorage.removeItem(CHAVE_USUARIO_LOGADO);
    } catch { /* ignora */ }
}

function isUsuarioAdmin(usuario) {
    return Boolean(usuario?.isAdmin);
}

function limparSessaoUsuario() {
    try {
        localStorage.removeItem(CHAVE_USUARIO_LOGADO);
        sessionStorage.removeItem(CHAVE_USUARIO_LOGADO);
    } catch { /* ignora */ }
    limparAuthToken();
}

// Login ou saída em outra aba: atualiza o cabeçalho desta também.
window.addEventListener('storage', function (evento) {
    if (evento.key === CHAVE_USUARIO_LOGADO) {
        window.dispatchEvent(new Event('auth-changed'));
    }
});

function atualizarEstadoAuthLayout() {
    const usuario = getUsuarioLogado();
    const $entrar = $('#btnEntrar');
    const $sair = $('#btnSair');
    const $admin = $('#navPainelAdminItem');
    const $perfil = $('#navPerfilItem');
    const $userCard = $('#sidebarUserCard');

    if (!usuario) {
        $entrar.removeClass('d-none');
        $sair.addClass('d-none');
        $admin.addClass('d-none');
        $perfil.addClass('d-none');
        $userCard.addClass('d-none');
        return;
    }

    const ehAdmin = isUsuarioAdmin(usuario);
    $('#sidebarUserAvatar').html(renderAvatarHtml(usuario.fotoPerfil, usuario.nome, 40));
    $('#sidebarUserName').text(usuario.nome || 'Usuário');
    $('#sidebarUserRole').text(ehAdmin ? 'Administrador' : 'Cliente');
    $userCard.removeClass('d-none');

    $entrar.addClass('d-none');
    $sair.removeClass('d-none');
    $admin.toggleClass('d-none', !ehAdmin);
    $perfil.removeClass('d-none');
}

function marcarLinkAtivoSidebar() {
    const path = (window.location.pathname || '/').toLowerCase().replace(/\/+$/, '') || '/';
    $('.sidebar-nav__link').each(function () {
        const target = String($(this).data('nav-path') || '/').toLowerCase();
        const ativo = target === '/' ? (path === '/' || path === '/index') : path.startsWith(target);
        $(this).toggleClass('active', ativo);
    });
}

$(document).ready(function () {
    atualizarTextoTemaSidebar(getTemaAtual());
    atualizarEstadoAuthLayout();
    marcarLinkAtivoSidebar();

    $('#btnThemeToggle, #btnThemeToggleSidebar').on('click', function () {
        alternarTema();
    });

    $('#btnSair').on('click', async function () {
        const confirmado = await alertaConfirmacao({
            titulo: 'Sair da conta',
            texto: 'Deseja encerrar sua sessão agora?',
            textoConfirmar: 'Sair'
        });

        if (!confirmado) {
            return;
        }

        limparSessaoUsuario();
        window.location.href = '/';
    });

    window.addEventListener('auth-changed', function () {
        atualizarEstadoAuthLayout();
    });
});
