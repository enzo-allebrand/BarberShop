let adminAutoRefreshId = null;
let manualServicos = [];
let datasFolga = [];
let dashboardChart = null;
let ultimosDadosDashboard = { categorias: [], valores: [] };
const operacoesAgendamentoEmAndamento = new Set();
const sequenciaPainel = criarSequenciaBuscas();
// usuarioId -> Promise com a foto (base64 ou ''): cada foto é baixada uma vez por visita ao painel.
const fotosClientes = new Map();
let atualizacaoAutomaticaEmAndamento = false;
let funcionariosAdmin = [];
let modalAgenda = null;
const sequenciaPreviaAgenda = criarSequenciaBuscas();

$(document).ready(async function () {
    applyPhoneMask('#manualTelefoneCliente');
    applyPhoneMask('#funcionarioTelefone');
    applyPhoneMask('#paramTelefonePrincipal');
    applyPhoneMask('#paramTelefoneSecundario');

    $('#adminLoginForm').on('submit', async function (event) {
        event.preventDefault();
        await autenticarAdmin();
    });

    $('#novoServicoForm').on('submit', async function (event) {
        event.preventDefault();
        await cadastrarServico();
    });

    $('#novoFuncionarioForm').on('submit', async function (event) {
        event.preventDefault();
        await cadastrarFuncionario();
    });

    $('#filtroDataAgenda').on('change', async function () {
        await carregarAgendamentosEInsights();
    });

    $('#filtroFuncionarioDashboard').on('change', async function () {
        await carregarDashboard();
    });

    $('#manualData, #manualServico, #manualFuncionario').on('change', async function () {
        await carregarHorariosManual();
    });

    $('#agendamentoManualForm').on('submit', async function (event) {
        event.preventDefault();
        await criarAgendamentoManual();
    });

    $('#btnAdicionarFolga').on('click', function () {
        adicionarFolga();
    });

    configurarModalAgenda();

    $('#parametrosForm').on('submit', async function (event) {
        event.preventDefault();
        await salvarParametros();
    });

    $('#btnAtualizarPainel').on('click', async function () {
        await carregarTudoAdmin(false);
    });

    $('#adminSair').on('click', async function () {
        const confirmado = await alertaConfirmacao({
            titulo: 'Sair do painel',
            texto: 'Deseja encerrar sua sessão administrativa?',
            textoConfirmar: 'Sair'
        });

        if (!confirmado) {
            return;
        }

        limparSessaoUsuario();
        pararAutoRefreshAdmin();
        atualizarEstadoAuthLayout();
        exibirLogin();
    });

    window.addEventListener('theme-changed', function () {
        atualizarTemaGrafico();
    });

    prepararDatasPadrao();
    await validarSessaoAdminInicial();
});

async function validarSessaoAdminInicial() {
    const usuarioLocal = getUsuarioLogado();

    if (!usuarioLocal) {
        exibirLogin();
        return;
    }

    if (!isUsuarioAdmin(usuarioLocal)) {
        exibirLogin();
        await alertaAviso('Sua conta não possui permissão de administrador. Faça login com uma conta administrativa.');
        return;
    }

    try {
        const perfilServidor = await Usuarios_Me();
        if (!isUsuarioAdmin(perfilServidor)) {
            limparSessaoUsuario();
            window.dispatchEvent(new Event('auth-changed'));
            exibirLogin();
            await alertaAviso('Acesso restrito a administradores.');
            return;
        }

        salvarSessaoUsuario({ ...usuarioLocal, ...perfilServidor });
        window.dispatchEvent(new Event('auth-changed'));

        exibirPainel();
        await carregarTudoAdmin(false);
        iniciarAutoRefreshAdmin();
    } catch {
        exibirLogin();
    }
}

async function autenticarAdmin() {
    const $btn = $('#btnAdminLogin');
    const payload = {
        usuario: $('#adminUsuario').val().trim(),
        senha: $('#adminSenha').val().trim()
    };

    if (!payload.usuario || !payload.senha) {
        await alertaAviso('Informe usuário e senha.');
        return;
    }

    try {
        $btn.prop('disabled', true).text('Validando...');
        const usuario = await Login_LogarAdmin(payload);
        salvarSessaoUsuario(usuario);
        window.dispatchEvent(new Event('auth-changed'));

        exibirPainel();
        await carregarTudoAdmin(false);
        iniciarAutoRefreshAdmin();
    } catch (erro) {
        if (erro.status === 403) {
            await alertaErro('Você não tem permissão para acessar o painel administrativo.', 'Acesso negado');
            return;
        }
        await alertaRetornoErro(erro, 'Não foi possível validar o acesso administrativo.');
    } finally {
        $btn.prop('disabled', false).text('Entrar no painel');
    }
}

function exibirPainel() {
    $('#adminLoginCard').addClass('d-none');
    $('#adminPainel').removeClass('d-none');
}

function exibirLogin() {
    pararAutoRefreshAdmin();
    $('#adminPainel').addClass('d-none');
    $('#adminLoginCard').removeClass('d-none');
    $('#adminLoginForm')[0].reset();
}

function iniciarAutoRefreshAdmin() {
    pararAutoRefreshAdmin();
    adminAutoRefreshId = window.setInterval(async function () {
        // Conexão lenta: não empilha uma atualização em cima da outra.
        if ($('#adminPainel').hasClass('d-none') || document.hidden || atualizacaoAutomaticaEmAndamento) {
            return;
        }
        atualizacaoAutomaticaEmAndamento = true;
        try {
            await carregarPainel(true);
        } finally {
            atualizacaoAutomaticaEmAndamento = false;
        }
    }, 15000);
}

function pararAutoRefreshAdmin() {
    if (!adminAutoRefreshId) {
        return;
    }
    window.clearInterval(adminAutoRefreshId);
    adminAutoRefreshId = null;
}

async function carregarTudoAdmin(silencioso = false) {
    await Promise.all([
        carregarPainel(silencioso),
        carregarServicosParaManual(),
        carregarFuncionariosParaManual(),
        carregarFuncionariosAdmin(silencioso),
        carregarParametros()
    ]);
}

async function carregarPainel(silencioso = false) {
    await Promise.all([
        carregarServicosAdmin(silencioso),
        carregarAgendamentosEInsights(silencioso),
        carregarDashboard()
    ]);
}

async function tratarSessaoExpiradaSeNecessario(erro) {
    if (erro?.status === 401 || erro?.status === 403) {
        pararAutoRefreshAdmin();
        exibirLogin();
        await alertaAviso('Sua sessão administrativa expirou ou foi revogada. Faça login novamente.');
        return true;
    }
    return false;
}

/* ===== Serviços ===== */
async function cadastrarServico() {
    const $btn = $('#btnCadastrarServico');
    const duracaoMinutos = Number($('#servicoDuracao').val());
    const nome = $('#servicoNome').val().trim();
    const valor = Number($('#servicoValor').val());

    if (!nome || !valor || !duracaoMinutos) {
        await alertaAviso('Preencha nome, duração e valor do serviço.');
        return;
    }

    const h = String(Math.floor(duracaoMinutos / 60)).padStart(2, '0');
    const m = String(duracaoMinutos % 60).padStart(2, '0');

    const payload = {
        nome,
        descricao: $('#servicoDescricao').val().trim() || null,
        duracao: `${h}:${m}:00`,
        valor
    };

    try {
        $btn.prop('disabled', true).text('Cadastrando...');
        const resposta = await Servicos_Incluir(payload);

        $('#novoServicoForm')[0].reset();
        $('#servicoDuracao').val('30');

        await Promise.all([
            carregarServicosAdmin(false),
            carregarServicosParaManual(),
            carregarAgendamentosEInsights(true)
        ]);

        await alertaRetorno(resposta, 'Serviço cadastrado com sucesso.');
    } catch (erro) {
        if (await tratarSessaoExpiradaSeNecessario(erro)) return;
        await alertaRetornoErro(erro, 'Não foi possível cadastrar o serviço.');
    } finally {
        $btn.prop('disabled', false).text('Cadastrar serviço');
    }
}

async function carregarServicosAdmin(silencioso = false) {
    const body = $('#adminServicosBody');
    if (!silencioso) {
        body.html('<tr><td colspan="4" class="text-muted">Carregando...</td></tr>');
    }

    try {
        const servicos = await Servicos_ListarTodos();
        const ativosCount = (servicos || []).filter(item => Boolean(item.ativo)).length;
        $('#insightServicosAtivos').text(String(ativosCount));

        if (!servicos || servicos.length === 0) {
            body.html('<tr><td colspan="4" class="text-muted">Nenhum serviço cadastrado.</td></tr>');
            return;
        }

        body.empty();
        servicos.forEach(function (item) {
            const { id, nome, ativo, valor, duracao } = item;

            body.append(`
                <tr>
                    <td>${escapeHtml(nome)}</td>
                    <td>${formatTimeValue(duracao)}</td>
                    <td>${formatCurrencyBr(valor)}</td>
                    <td>
                        <button type="button"
                                class="btn btn-sm ${ativo ? 'btn-success' : 'btn-outline-theme'}"
                                data-servico-status-id="${id}"
                                data-ativo="${ativo}">
                            ${ativo ? 'Ativo' : 'Inativo'}
                        </button>
                    </td>
                </tr>
            `);
        });

        $('[data-servico-status-id]').off('click').on('click', async function () {
            const id = Number($(this).data('servico-status-id'));
            const ativoAtual = String($(this).data('ativo')).toLowerCase() === 'true';
            const $btn = $(this);

            $btn.prop('disabled', true).text('Aguarde...');

            try {
                const resposta = await Servicos_AlterarStatus(id, !ativoAtual);
                await Promise.all([
                    carregarServicosAdmin(true),
                    carregarServicosParaManual()
                ]);
                await alertaRetorno(resposta, `Serviço ${!ativoAtual ? 'ativado' : 'desativado'} com sucesso.`);
            } catch (erro) {
                if (await tratarSessaoExpiradaSeNecessario(erro)) return;
                await alertaRetornoErro(erro, 'Não foi possível alterar o status do serviço.');
                $btn.prop('disabled', false).text(ativoAtual ? 'Ativo' : 'Inativo');
            }
        });
    } catch (erro) {
        if (await tratarSessaoExpiradaSeNecessario(erro)) return;
        body.html('<tr><td colspan="4" class="text-danger">Erro ao carregar serviços.</td></tr>');
    }
}

/* ===== Funcionários ===== */
async function cadastrarFuncionario() {
    const $btn = $('#btnCadastrarFuncionario');
    const payload = {
        nome: $('#funcionarioNome').val().trim(),
        numeroTelefone: $('#funcionarioTelefone').val().trim(),
        senha: $('#funcionarioSenha').val().trim()
    };

    if (!payload.nome || !payload.numeroTelefone || !payload.senha) {
        await alertaAviso('Preencha nome, telefone e senha do funcionário.');
        return;
    }

    if (payload.senha.length < 6) {
        await alertaAviso('A senha deve ter pelo menos 6 caracteres.');
        return;
    }

    try {
        $btn.prop('disabled', true).text('Cadastrando...');
        const resposta = await Funcionarios_Cadastrar(payload);
        $('#novoFuncionarioForm')[0].reset();

        await Promise.all([
            carregarFuncionariosAdmin(false),
            carregarFuncionariosParaManual()
        ]);

        await alertaRetorno(resposta, 'Funcionário cadastrado com sucesso.');
    } catch (erro) {
        if (await tratarSessaoExpiradaSeNecessario(erro)) return;
        await alertaRetornoErro(erro, 'Não foi possível cadastrar o funcionário.');
    } finally {
        $btn.prop('disabled', false).text('Cadastrar funcionário');
    }
}

async function carregarFuncionariosAdmin(silencioso = false) {
    const body = $('#adminFuncionariosBody');
    if (!silencioso) {
        body.html('<tr><td colspan="4" class="text-muted">Carregando...</td></tr>');
    }

    try {
        const funcionarios = await Funcionarios_Listar();
        funcionariosAdmin = funcionarios || [];

        if (!funcionarios || funcionarios.length === 0) {
            body.html('<tr><td colspan="4" class="text-muted">Nenhum funcionário cadastrado.</td></tr>');
            return;
        }

        body.empty();
        funcionarios.forEach(function (item) {
            const { id, nome, numeroTelefone, ativo, fotoPerfil, agenda } = item;
            const situacao = textoSituacaoAgenda(agenda);

            body.append(`
                <tr>
                    <td>
                        <div class="d-flex align-items-center gap-2">
                            ${renderAvatarHtml(fotoPerfil, nome, 30)}
                            <span>${escapeHtml(nome)}</span>
                        </div>
                    </td>
                    <td>${escapeHtml(formatPhoneBr(numeroTelefone) || numeroTelefone || '-')}</td>
                    <td class="agenda-celula">
                        <div class="small">${escapeHtml(agenda?.descricao || 'Sempre aberta')}</div>
                        ${situacao ? `<div class="small text-muted">${escapeHtml(situacao)}</div>` : ''}
                        <button type="button" class="btn btn-sm btn-outline-theme mt-1" data-agenda-funcionario-id="${id}">Configurar</button>
                    </td>
                    <td>
                        <button type="button"
                                class="btn btn-sm ${ativo ? 'btn-success' : 'btn-outline-theme'}"
                                data-funcionario-status-id="${id}"
                                data-ativo="${ativo}">
                            ${ativo ? 'Ativo' : 'Inativo'}
                        </button>
                    </td>
                </tr>
            `);
        });

        $('[data-agenda-funcionario-id]').off('click').on('click', function () {
            abrirConfiguracaoAgenda(Number($(this).data('agenda-funcionario-id')));
        });

        $('[data-funcionario-status-id]').off('click').on('click', async function () {
            const id = Number($(this).data('funcionario-status-id'));
            const ativoAtual = String($(this).data('ativo')).toLowerCase() === 'true';
            const $btn = $(this);

            $btn.prop('disabled', true).text('Aguarde...');

            try {
                const resposta = await Funcionarios_AlterarStatus(id, !ativoAtual);
                await Promise.all([
                    carregarFuncionariosAdmin(true),
                    carregarFuncionariosParaManual()
                ]);
                await alertaRetorno(resposta, `Funcionário ${!ativoAtual ? 'ativado' : 'desativado'} com sucesso.`);
            } catch (erro) {
                if (await tratarSessaoExpiradaSeNecessario(erro)) return;
                await alertaRetornoErro(erro, 'Não foi possível alterar o status do funcionário.');
                $btn.prop('disabled', false).text(ativoAtual ? 'Ativo' : 'Inativo');
            }
        });
    } catch (erro) {
        if (await tratarSessaoExpiradaSeNecessario(erro)) return;
        body.html('<tr><td colspan="3" class="text-danger">Erro ao carregar funcionários.</td></tr>');
    }
}

async function carregarFuncionariosParaManual() {
    try {
        const funcionarios = await Funcionarios_ListarAtivos();

        const seletorManual = $('#manualFuncionario');
        const valorManualAtual = seletorManual.val();
        seletorManual.empty().append('<option value="">Selecione...</option>');

        const seletorDashboard = $('#filtroFuncionarioDashboard');
        const valorDashboardAtual = seletorDashboard.val();
        seletorDashboard.empty().append('<option value="">Todos os funcionários</option>');

        (funcionarios || []).forEach(function ({ id, nome }) {
            seletorManual.append(`<option value="${id}">${escapeHtml(nome)}</option>`);
            seletorDashboard.append(`<option value="${id}">${escapeHtml(nome)}</option>`);
        });

        if (valorManualAtual) {
            seletorManual.val(valorManualAtual);
        }
        if (valorDashboardAtual) {
            seletorDashboard.val(valorDashboardAtual);
        }
    } catch {
        $('#manualFuncionario').empty().append('<option value="">Erro ao carregar funcionários</option>');
    }
}

/* ===== Dashboard 7 dias ===== */
function obterOpcoesTemaGrafico() {
    const modo = getTemaAtual();
    // Cores vêm dos tokens de site.css (--muted, --table-border, --chart-bar), lidas a cada troca de tema
    const estilo = getComputedStyle(document.documentElement);
    const token = (nome, padrao) => estilo.getPropertyValue(nome).trim() || padrao;
    const corTexto = token('--muted', '#a3a3b2');
    const corGrade = token('--table-border', '#282832');
    const corBarra = token('--chart-bar', '#d4a359');

    return {
        theme: { mode: modo },
        colors: [corBarra],
        chart: { background: 'transparent' },
        grid: { borderColor: corGrade },
        xaxis: { labels: { style: { colors: corTexto } } },
        yaxis: { labels: { style: { colors: corTexto } } }
    };
}

function atualizarTemaGrafico() {
    if (!dashboardChart) return;
    dashboardChart.updateOptions({
        ...obterOpcoesTemaGrafico(),
        xaxis: {
            categories: ultimosDadosDashboard.categorias,
            labels: obterOpcoesTemaGrafico().xaxis.labels
        }
    });
}

async function carregarDashboard() {
    const funcionarioId = $('#filtroFuncionarioDashboard').val() || null;

    try {
        const dados = await Agendamentos_ObterDashboard(funcionarioId);
        const categorias = (dados || []).map(d => formatDateBrShort(String(d.data).slice(0, 10)));
        const valores = (dados || []).map(d => d.quantidade);
        ultimosDadosDashboard = { categorias, valores };

        const temaOpts = obterOpcoesTemaGrafico();

        if (!dashboardChart) {
            dashboardChart = new ApexCharts(document.querySelector('#chartAgendamentos7Dias'), {
                chart: { type: 'bar', height: 250, toolbar: { show: false }, background: 'transparent' },
                series: [{ name: 'Agendamentos', data: valores }],
                plotOptions: { bar: { borderRadius: 6, columnWidth: '48%' } },
                xaxis: { categories: categorias, labels: temaOpts.xaxis.labels },
                yaxis: { forceNiceScale: true, labels: temaOpts.yaxis.labels },
                grid: temaOpts.grid,
                colors: temaOpts.colors,
                dataLabels: { enabled: true },
                theme: temaOpts.theme
            });
            dashboardChart.render();
        } else {
            dashboardChart.updateOptions({
                ...temaOpts,
                xaxis: { categories: categorias, labels: temaOpts.xaxis.labels }
            });
            dashboardChart.updateSeries([{ name: 'Agendamentos', data: valores }]);
        }
    } catch (erro) {
        await tratarSessaoExpiradaSeNecessario(erro);
    }
}

/* ===== Solicitações Pendentes + Agenda do Dia ===== */
async function carregarAgendamentosEInsights(silencioso = false) {
    const solicitacoesBody = $('#adminSolicitacoesBody');
    const agendaBody = $('#adminAgendaBody');
    const dataSelecionada = $('#filtroDataAgenda').val();

    if (!silencioso) {
        solicitacoesBody.html('<tr><td colspan="7" class="text-muted">Carregando...</td></tr>');
        agendaBody.html('<tr><td colspan="7" class="text-muted">Carregando...</td></tr>');
    }

    const busca = sequenciaPainel.proxima();
    try {
        const painel = await Agendamentos_ObterPainel(dataSelecionada);
        if (!sequenciaPainel.ehUltima(busca)) {
            return;
        }

        const pendentes = painel?.pendentes || [];
        const agendaDoDia = painel?.agendaDoDia || [];

        atualizarInsightsAgendamentos(pendentes, agendaDoDia);
        renderizarSolicitacoesPendentes(solicitacoesBody, pendentes);
        renderizarAgendaDoDia(agendaBody, agendaDoDia);
        carregarFotosClientes([...pendentes, ...agendaDoDia]);
    } catch (erro) {
        if (!sequenciaPainel.ehUltima(busca)) return;
        if (await tratarSessaoExpiradaSeNecessario(erro)) return;
        solicitacoesBody.html('<tr><td colspan="7" class="text-danger">Erro ao carregar solicitações pendentes.</td></tr>');
        agendaBody.html('<tr><td colspan="7" class="text-danger">Erro ao carregar agendamentos.</td></tr>');
    }
}

// Avatar do cliente: placeholder na hora; a foto entra quando chegar (do cache, nas atualizações seguintes).
function htmlAvatarCliente(item) {
    return `<span data-foto-usuario="${item.clienteTemFoto ? Number(item.clienteUsuarioId) : ''}">${renderAvatarHtml(null, item.clienteNome, 30)}</span>`;
}

function carregarFotosClientes(itens) {
    const ids = [...new Set(itens.filter(x => x.clienteTemFoto && x.clienteUsuarioId).map(x => Number(x.clienteUsuarioId)))];

    ids.forEach(function (usuarioId) {
        if (!fotosClientes.has(usuarioId)) {
            fotosClientes.set(usuarioId, Usuarios_ObterFotoPerfil(usuarioId).catch(() => ''));
        }

        fotosClientes.get(usuarioId).then(function (foto) {
            if (!foto) return;
            $(`[data-foto-usuario="${usuarioId}"]`).each(function () {
                const nome = $(this).closest('tr').find('[data-nome-cliente]').text();
                $(this).html(renderAvatarHtml(foto, nome, 30));
            });
        });
    });
}

function atualizarInsightsAgendamentos(pendentes, agendamentosDia) {
    const agora = new Date();
    const data = $('#filtroDataAgenda').val();

    const ativosDia = (agendamentosDia || []).filter(item => Number(item.statusAgendamento) !== 3);
    const proximos = ativosDia.filter(function (item) {
        const horario = formatTimeValue(item.horarioAgendamento);
        if (!horario || !data) return false;
        return new Date(`${data}T${horario}:00`) >= agora;
    });

    $('#insightPendentes').text(String((pendentes || []).length));
    $('#insightAgendamentosHoje').text(String(ativosDia.length));
    $('#insightProximosClientes').text(String(proximos.length));
}

function renderizarSolicitacoesPendentes(body, pendentes) {
    if (!pendentes || pendentes.length === 0) {
        body.html('<tr><td colspan="7" class="text-muted">Nenhuma solicitação pendente.</td></tr>');
        return;
    }

    body.empty();
    pendentes.forEach(function (item) {
        const { id, dataAgendamento, horarioAgendamento, observacao, clienteNome, clienteTelefone, servicoNome, funcionarioNome } = item;
        const obsHtml = observacao ? `<div class="small text-muted">${escapeHtml(observacao)}</div>` : '';

        body.append(`
            <tr>
                <td class="text-nowrap">${formatDateBr(String(dataAgendamento).slice(0, 10))}</td>
                <td class="text-nowrap">${formatTimeValue(horarioAgendamento)}</td>
                <td>
                    <div class="d-flex align-items-center gap-2">
                        ${htmlAvatarCliente(item)}
                        <div>
                            <div data-nome-cliente>${escapeHtml(clienteNome || '-')}</div>
                            ${obsHtml}
                        </div>
                    </div>
                </td>
                <td class="text-nowrap">${escapeHtml(formatPhoneBr(clienteTelefone) || clienteTelefone || '-')}</td>
                <td>${escapeHtml(servicoNome || '-')}</td>
                <td>${escapeHtml(funcionarioNome || '-')}</td>
                <td>
                    <div class="d-flex gap-1 flex-wrap">
                        <button type="button" class="btn btn-sm btn-success" data-aprovar-solicitacao-id="${id}">
                            Aprovar
                        </button>
                        <button type="button" class="btn btn-sm btn-outline-danger" data-cancelar-agendamento-id="${id}" data-origem="solicitacao">
                            Recusar
                        </button>
                    </div>
                </td>
            </tr>
        `);
    });

    $('[data-aprovar-solicitacao-id]').off('click').on('click', async function () {
        await abrirAprovacaoSolicitacao(Number($(this).data('aprovar-solicitacao-id')), $(this));
    });

    $('[data-cancelar-agendamento-id]').off('click').on('click', async function () {
        const id = Number($(this).data('cancelar-agendamento-id'));
        const origem = $(this).data('origem');
        await cancelarAgendamentoAdmin(id, origem === 'solicitacao', $(this));
    });
}

function renderizarAgendaDoDia(body, filtrados) {
    if (!filtrados || filtrados.length === 0) {
        body.html('<tr><td colspan="7" class="text-muted">Nenhum agendamento encontrado para esta data.</td></tr>');
        return;
    }

    body.empty();
    filtrados.forEach(function (item) {
        const { id, horarioAgendamento, statusAgendamento, observacao, clienteNome, clienteTelefone, servicoNome, funcionarioNome } = item;
        const cancelado = Number(statusAgendamento) === 3;
        const obsHtml = observacao ? `<div class="small text-muted">${escapeHtml(observacao)}</div>` : '';

        body.append(`
            <tr>
                <td class="text-nowrap">${formatTimeValue(horarioAgendamento)}</td>
                <td>
                    <div class="d-flex align-items-center gap-2">
                        ${htmlAvatarCliente(item)}
                        <div>
                            <div data-nome-cliente>${escapeHtml(clienteNome || '-')}</div>
                            ${obsHtml}
                        </div>
                    </div>
                </td>
                <td class="text-nowrap">${escapeHtml(formatPhoneBr(clienteTelefone) || clienteTelefone || '-')}</td>
                <td>${escapeHtml(servicoNome || '-')}</td>
                <td>${escapeHtml(funcionarioNome || '-')}</td>
                <td>${renderStatusBadge(statusAgendamento)}</td>
                <td>
                    ${cancelado
                        ? '<span class="text-muted small">—</span>'
                        : `<button type="button" class="btn btn-sm btn-outline-danger" data-cancelar-agendamento-id="${id}" data-origem="agenda">Cancelar</button>`}
                </td>
            </tr>
        `);
    });

    $('[data-cancelar-agendamento-id]').off('click').on('click', async function () {
        const id = Number($(this).data('cancelar-agendamento-id'));
        const origem = $(this).data('origem');
        await cancelarAgendamentoAdmin(id, origem === 'solicitacao', $(this));
    });
}

async function abrirAprovacaoSolicitacao(id, $botao) {
    if (operacoesAgendamentoEmAndamento.has(id)) {
        return;
    }

    operacoesAgendamentoEmAndamento.add(id);
    $botao?.prop('disabled', true).text('Aprovando...');

    try {
        const resposta = await Agendamentos_AprovarSolicitacao(id);
        const linkWhatsapp = resposta?.data?.url || resposta?.url || (typeof resposta === 'string' ? resposta : null);

        await Promise.all([carregarPainel(true), carregarHorariosManual()]);

        const novaAba = linkWhatsapp ? window.open(linkWhatsapp, '_blank', 'noopener,noreferrer') : null;

        if (linkWhatsapp && !novaAba && window.Swal) {
            await Swal.fire({
                icon: 'success',
                title: 'Solicitação aprovada!',
                html: `<p class="mb-3">O navegador bloqueou a abertura automática do WhatsApp. Clique no botão abaixo para enviar a confirmação ao cliente.</p>
                       <a href="${escapeHtml(linkWhatsapp)}" target="_blank" rel="noopener noreferrer" class="btn btn-success">Abrir WhatsApp</a>`,
                confirmButtonText: 'Fechar',
                customClass: { popup: 'barber-swal' }
            });
        } else {
            await alertaRetorno(resposta, 'Solicitação aprovada com sucesso!');
        }
    } catch (erro) {
        if (await tratarSessaoExpiradaSeNecessario(erro)) return;
        await alertaRetornoErro(erro, 'Não foi possível aprovar a solicitação.');
    } finally {
        operacoesAgendamentoEmAndamento.delete(id);
        $botao?.prop('disabled', false).text('Aprovar');
    }
}

async function cancelarAgendamentoAdmin(id, ehSolicitacao, $botao) {
    if (operacoesAgendamentoEmAndamento.has(id)) {
        return;
    }

    const confirmado = await alertaConfirmacao({
        titulo: ehSolicitacao ? 'Recusar solicitação' : 'Cancelar agendamento',
        texto: ehSolicitacao
            ? 'Deseja recusar esta solicitação? O horário ficará livre novamente.'
            : 'Deseja cancelar este agendamento? O horário ficará livre novamente.',
        textoConfirmar: ehSolicitacao ? 'Recusar' : 'Cancelar agendamento',
        perigoso: true
    });

    if (!confirmado) {
        return;
    }

    operacoesAgendamentoEmAndamento.add(id);
    $botao?.prop('disabled', true).text('Aguarde...');

    try {
        const resposta = await Agendamentos_Cancelar(id);
        await Promise.all([carregarPainel(true), carregarHorariosManual()]);
        await alertaRetorno(resposta, 'Agendamento cancelado com sucesso.');
    } catch (erro) {
        if (await tratarSessaoExpiradaSeNecessario(erro)) return;
        await alertaRetornoErro(erro, 'Não foi possível cancelar o agendamento.');
    } finally {
        operacoesAgendamentoEmAndamento.delete(id);
        $botao?.prop('disabled', false).text(ehSolicitacao ? 'Recusar' : 'Cancelar');
    }
}

/* ===== Agendamento Manual ===== */
async function carregarServicosParaManual() {
    const seletor = $('#manualServico');
    try {
        manualServicos = await Servicos_ListarAtivos();
        const valorAtual = seletor.val();

        seletor.empty().append('<option value="">Selecione...</option>');
        (manualServicos || []).forEach(function ({ id, nome }) {
            seletor.append(`<option value="${id}">${escapeHtml(nome)}</option>`);
        });

        if (valorAtual) {
            seletor.val(valorAtual);
        }

        await carregarHorariosManual();
    } catch {
        seletor.empty().append('<option value="">Erro ao carregar serviços</option>');
    }
}

async function carregarHorariosManual() {
    const data = $('#manualData').val();
    const servicoId = Number($('#manualServico').val());
    const funcionarioId = Number($('#manualFuncionario').val());
    const seletor = $('#manualHorario');

    seletor.empty().append('<option value="">Selecione...</option>');
    if (!data || !servicoId || !funcionarioId) {
        return;
    }

    try {
        const horarios = await Agendamentos_ListarHorariosDisponiveis(data, servicoId, funcionarioId);
        if (!horarios || horarios.length === 0) {
            seletor.append('<option value="">Sem horários disponíveis</option>');
            return;
        }
        horarios.forEach(h => seletor.append(`<option value="${escapeHtml(h)}">${escapeHtml(h)}</option>`));
    } catch {
        seletor.append('<option value="">Erro ao carregar horários</option>');
    }
}

async function criarAgendamentoManual() {
    const $btn = $('#btnSalvarManual');
    const horarioVal = $('#manualHorario').val();
    const payload = {
        nomeCliente: $('#manualNomeCliente').val().trim(),
        numeroTelefoneCliente: $('#manualTelefoneCliente').val().trim() || null,
        servicoId: Number($('#manualServico').val()),
        funcionarioId: Number($('#manualFuncionario').val()),
        dataAgendamento: $('#manualData').val(),
        horarioAgendamento: horarioVal && horarioVal.length === 5 ? `${horarioVal}:00` : horarioVal,
        observacao: $('#manualObservacao').val().trim() || null
    };

    if (!payload.nomeCliente || !payload.servicoId || !payload.funcionarioId || !payload.dataAgendamento || !payload.horarioAgendamento) {
        await alertaAviso('Preencha nome, data, serviço, funcionário e horário.');
        return;
    }

    try {
        $btn.prop('disabled', true).text('Salvando...');
        const resposta = await Agendamentos_IncluirManual(payload);

        $('#agendamentoManualForm')[0].reset();
        $('#manualData').val(formatDateIso(new Date()));
        $('#manualHorario').empty().append('<option value="">Selecione...</option>');

        await Promise.all([carregarPainel(true), carregarHorariosManual()]);
        await alertaRetorno(resposta, 'Agendamento manual salvo com sucesso.');
    } catch (erro) {
        if (await tratarSessaoExpiradaSeNecessario(erro)) return;
        await carregarHorariosManual();
        await alertaRetornoErro(erro, 'Não foi possível salvar o agendamento manual.');
    } finally {
        $btn.prop('disabled', false).text('Salvar agendamento manual');
    }
}

/* ===== Parâmetros ===== */
async function carregarParametros() {
    try {
        const p = await Parametros_Obter();
        $('#paramHorarioAbertura').val(formatTimeValue(p.horarioAbertura));
        $('#paramHorarioFechamento').val(formatTimeValue(p.horarioFechamento));
        $('#paramDiasFuncionamento').val(String(p.diasFuncionamento ?? 2));
        $('#paramTelefonePrincipal').val(formatPhoneBr(p.telefonePrincipal || '') || p.telefonePrincipal || '');
        $('#paramTelefoneSecundario').val(formatPhoneBr(p.telefoneSecundario || '') || p.telefoneSecundario || '');
        $('#paramLocalizacao').val(p.localizacao || '');

        datasFolga = [...new Set((p.datasFolgaFeriado || []).map(x => String(x).slice(0, 10)))].sort();
        renderizarFolgas();
    } catch (erro) {
        await alertaRetornoErro(erro, 'Não foi possível carregar os parâmetros.');
    }
}

function adicionarFolga() {
    const data = $('#paramDataFolga').val();
    if (!data) {
        alertaAviso('Selecione uma data para adicionar como folga/feriado.');
        return;
    }
    if (datasFolga.includes(data)) {
        alertaAviso('Esta data já está na lista de folgas/feriados.');
        return;
    }
    datasFolga = [...datasFolga, data].sort();
    $('#paramDataFolga').val('');
    renderizarFolgas();
}

function removerFolga(data) {
    datasFolga = datasFolga.filter(item => item !== data);
    renderizarFolgas();
}

function renderizarFolgas() {
    const container = $('#folgasContainer');
    container.empty();

    if (datasFolga.length === 0) {
        container.append('<span class="text-muted small">Nenhuma folga/feriado cadastrado.</span>');
        return;
    }

    datasFolga.forEach(function (data) {
        container.append(`
            <span class="folga-badge">
                ${formatDateBr(data)}
                <button type="button" class="folga-badge__remove"
                        aria-label="Remover data"
                        data-folga-remove="${escapeHtml(data)}">&times;</button>
            </span>
        `);
    });

    $('[data-folga-remove]').off('click').on('click', function () {
        removerFolga($(this).data('folga-remove'));
    });
}

async function salvarParametros() {
    const $btn = $('#btnSalvarParametros');
    const horarioAbertura = $('#paramHorarioAbertura').val();
    const horarioFechamento = $('#paramHorarioFechamento').val();
    const telefonePrincipal = $('#paramTelefonePrincipal').val().trim();

    if (!horarioAbertura || !horarioFechamento) {
        await alertaAviso('Preencha os horários de abertura e fechamento.');
        return;
    }

    if (!telefonePrincipal) {
        await alertaAviso('Informe o telefone principal.');
        return;
    }

    const payload = {
        horarioAbertura: `${horarioAbertura}:00`,
        horarioFechamento: `${horarioFechamento}:00`,
        diasFuncionamento: Number($('#paramDiasFuncionamento').val()),
        datasFolgaFeriado: datasFolga,
        telefonePrincipal,
        telefoneSecundario: $('#paramTelefoneSecundario').val().trim() || null,
        localizacao: $('#paramLocalizacao').val().trim() || null
    };

    try {
        $btn.prop('disabled', true).text('Salvando...');
        const resposta = await Parametros_Salvar(payload);
        await Promise.all([carregarParametros(), carregarHorariosManual(), carregarPainel(true)]);
        await alertaRetorno(resposta, 'Parâmetros salvos com sucesso.');
    } catch (erro) {
        if (await tratarSessaoExpiradaSeNecessario(erro)) return;
        await alertaRetornoErro(erro, 'Não foi possível salvar os parâmetros.');
    } finally {
        $btn.prop('disabled', false).text('Salvar parâmetros');
    }
}

function prepararDatasPadrao() {
    const hoje = formatDateIso(new Date());
    $('#filtroDataAgenda').val(hoje);
    $('#manualData').val(hoje);
}

function renderStatusBadge(status) {
    const num = Number(status);
    if (num === 1) return '<span class="status-badge status-badge--pendente">Pendente</span>';
    if (num === 2) return '<span class="status-badge status-badge--aprovado">Aprovado</span>';
    if (num === 3) return '<span class="status-badge status-badge--cancelado">Cancelado</span>';
    return '<span class="status-badge">Desconhecido</span>';
}

/* ===== Abertura da agenda por profissional ===== */

function configurarModalAgenda() {
    const elemento = document.getElementById('modalAgenda');
    if (!elemento || !window.bootstrap) return;

    modalAgenda = new bootstrap.Modal(elemento);
    $('#agendaModo, #agendaDiaAbertura, #agendaHoraAbertura, #agendaUltimoDia, #agendaDiasJanela')
        .on('change input', atualizarFormularioAgenda);
    $('#formAgenda').on('submit', async function (event) {
        event.preventDefault();
        await salvarConfiguracaoAgenda();
    });
}

function abrirConfiguracaoAgenda(funcionarioId) {
    const funcionario = funcionariosAdmin.find(x => Number(x.id) === funcionarioId);
    if (!funcionario || !modalAgenda) return;

    $('#agendaFuncionarioId').val(funcionario.id);
    $('#agendaNomeFuncionario').text(funcionario.nome);
    $('#agendaModo').val(String(funcionario.agendaModo ?? 0));
    $('#agendaDiaAbertura').val(String(funcionario.agendaDiaAbertura ?? 0));
    $('#agendaHoraAbertura').val(formatTimeValue(funcionario.agendaHoraAbertura) !== '--:--' ? formatTimeValue(funcionario.agendaHoraAbertura) : '08:00');
    $('#agendaUltimoDia').val(String(funcionario.agendaUltimoDia ?? 6));
    $('#agendaDiasJanela').val(funcionario.agendaDiasJanela ?? 14);

    atualizarFormularioAgenda();
    modalAgenda.show();
}

function payloadAgenda() {
    const hora = $('#agendaHoraAbertura').val();
    return {
        funcionarioId: Number($('#agendaFuncionarioId').val()),
        modo: Number($('#agendaModo').val()),
        diaAbertura: Number($('#agendaDiaAbertura').val()),
        horaAbertura: hora ? `${hora}:00` : null,
        ultimoDia: Number($('#agendaUltimoDia').val()),
        diasJanela: Number($('#agendaDiasJanela').val()) || null
    };
}

// Mostra só os campos do modo escolhido e a prévia calculada pela API (mesma regra que vale no /agendar).
async function atualizarFormularioAgenda() {
    const modo = Number($('#agendaModo').val());
    $('#agendaCamposSemanal').toggleClass('d-none', modo !== 1);
    $('#agendaCamposJanela').toggleClass('d-none', modo !== 2);

    const $previa = $('#agendaPrevia');
    if (modo === 0) {
        $previa.text('Os clientes podem agendar em qualquer data futura.');
        return;
    }

    const consulta = sequenciaPreviaAgenda.proxima();
    try {
        const situacao = await Funcionarios_SimularAgenda(payloadAgenda());
        if (!sequenciaPreviaAgenda.ehUltima(consulta)) return;
        $previa.text(`Com essa regra, agora: ${textoSituacaoAgenda(situacao).replace(/^A agenda /, 'a agenda ')}`);
    } catch (erro) {
        if (!sequenciaPreviaAgenda.ehUltima(consulta)) return;
        $previa.text(extrairMensagemErro(erro, 'Confira os campos da agenda.'));
    }
}

async function salvarConfiguracaoAgenda() {
    const $btn = $('#btnSalvarAgenda');
    $btn.prop('disabled', true).text('Salvando...');

    try {
        const resposta = await Funcionarios_ConfigurarAgenda(payloadAgenda());
        modalAgenda.hide();
        await Promise.all([carregarFuncionariosAdmin(true), carregarFuncionariosParaManual()]);
        await alertaRetorno(resposta, 'Agenda do profissional atualizada.');
    } catch (erro) {
        if (await tratarSessaoExpiradaSeNecessario(erro)) return;
        await alertaRetornoErro(erro, 'Não foi possível salvar a agenda.');
    } finally {
        $btn.prop('disabled', false).text('Salvar agenda');
    }
}
