let usuarioAtual = null;
let modalRecorte = null;

// Estado do cropper circular em Canvas
const cropState = {
    img: null,
    scaleBase: 1,
    zoom: 1,
    rotationDeg: 0,
    offsetX: 0,
    offsetY: 0,
    dragging: false,
    lastX: 0,
    lastY: 0,
    pinchDist: null
};

$(document).ready(async function () {
    const sessaoLocal = getUsuarioLogado();
    if (!sessaoLocal) {
        window.location.href = '/entrar';
        return;
    }

    usuarioAtual = sessaoLocal;
    applyPhoneMask('#editarTelefone');
    preencherDadosPerfil(usuarioAtual);

    const modalEl = document.getElementById('modalRecorteFoto');
    if (modalEl && window.bootstrap) {
        modalRecorte = new bootstrap.Modal(modalEl);
        modalEl.addEventListener('hidden.bs.modal', function () {
            $('#inputFoto').val('');
            cropState.img = null;
        });
    }

    // Valida sessão e atualiza perfil a partir do servidor
    try {
        const perfilServidor = await Usuarios_Me();
        usuarioAtual = { ...usuarioAtual, ...perfilServidor };
        salvarSessaoUsuario(usuarioAtual);
        window.dispatchEvent(new Event('auth-changed'));
        preencherDadosPerfil(usuarioAtual);
    } catch (erro) {
        if (erro?.status === 401) {
            await alertaAviso('Sua sessão expirou. Faça login novamente.');
            window.location.href = '/entrar';
            return;
        }
    }

    inicializarEventosCropper();
    await Promise.all([carregarServicosFixo(), carregarHorariosFixos()]);

    $('#btnEscolherFoto').on('click', function () {
        $('#inputFoto').trigger('click');
    });

    $('#inputFoto').on('change', function () {
        const file = this.files?.[0];
        if (!file) {
            return;
        }
        abrirModalRecorte(file);
    });

    $('#formEditarPerfil').on('submit', async function (e) {
        e.preventDefault();
        await salvarDadosPerfil();
    });

    $('#formHorarioFixo').on('submit', async function (e) {
        e.preventDefault();
        await incluirHorarioFixo();
    });
});

function preencherDadosPerfil(usuario) {
    $('#fotoContainer').html(renderAvatarHtml(usuario.fotoPerfil, usuario.nome, 152));
    $('#perfilNomeResumo').text(usuario.nome || '');
    $('#editarNome').val(usuario.nome || '');
    $('#editarTelefone').val(formatPhoneBr(usuario.numeroTelefone || ''));
}

async function salvarDadosPerfil() {
    const $btn = $('#btnSalvarPerfil');
    const payload = {
        nome: $('#editarNome').val().trim(),
        numeroTelefone: $('#editarTelefone').val().trim()
    };

    if (!payload.nome || !payload.numeroTelefone) {
        await alertaAviso('Informe nome e telefone.');
        return;
    }

    try {
        $btn.prop('disabled', true).text('Salvando...');
        const resposta = await Usuarios_Editar(payload);

        usuarioAtual.nome = payload.nome;
        usuarioAtual.numeroTelefone = onlyDigits(payload.numeroTelefone);
        salvarSessaoUsuario(usuarioAtual);
        window.dispatchEvent(new Event('auth-changed'));
        preencherDadosPerfil(usuarioAtual);

        await alertaRetorno(resposta, 'Dados atualizados com sucesso!');
    } catch (erro) {
        if (erro?.status === 401) {
            await alertaAviso('Sua sessão expirou. Faça login novamente.');
            window.location.href = '/entrar';
            return;
        }
        await alertaRetornoErro(erro, 'Não foi possível salvar seus dados.');
    } finally {
        $btn.prop('disabled', false).text('Salvar alterações');
    }
}

/* ===== Recorte Interativo de Foto de Perfil ===== */
function abrirModalRecorte(file) {
    const tiposPermitidos = ['image/png', 'image/jpeg', 'image/webp'];
    if (!tiposPermitidos.includes(file.type)) {
        alertaAviso('Selecione uma imagem PNG, JPG ou WebP.');
        $('#inputFoto').val('');
        return;
    }

    if (file.size > 10 * 1024 * 1024) {
        alertaAviso('A imagem selecionada é muito grande (máximo 10 MB para pré-visualização).');
        $('#inputFoto').val('');
        return;
    }

    const reader = new FileReader();
    reader.onload = function (ev) {
        const img = new Image();
        img.onload = function () {
            cropState.img = img;
            resetarCropState();
            desenharCropper();
            modalRecorte?.show();
        };
        img.onerror = function () {
            alertaErro('Não foi possível ler a imagem selecionada.');
            $('#inputFoto').val('');
        };
        img.src = ev.target.result;
    };
    reader.readAsDataURL(file);
}

function resetarCropState() {
    if (!cropState.img) return;
    const canvasSize = 320;
    const minDim = Math.min(cropState.img.width, cropState.img.height);
    cropState.scaleBase = canvasSize / minDim;
    cropState.zoom = 1;
    cropState.rotationDeg = 0;
    cropState.offsetX = 0;
    cropState.offsetY = 0;
    $('#cropperZoom').val('1');
    $('#cropperZoomValor').text('100%');
}

function limitarOffsetsCropper() {
    if (!cropState.img) return;
    const canvasSize = 320;
    const scale = cropState.scaleBase * cropState.zoom;
    const rotRad = (cropState.rotationDeg % 180) !== 0;
    const drawW = (rotRad ? cropState.img.height : cropState.img.width) * scale;
    const drawH = (rotRad ? cropState.img.width : cropState.img.height) * scale;

    const maxX = Math.max(0, (drawW - canvasSize) / 2);
    const maxY = Math.max(0, (drawH - canvasSize) / 2);

    cropState.offsetX = Math.min(maxX, Math.max(-maxX, cropState.offsetX));
    cropState.offsetY = Math.min(maxY, Math.max(-maxY, cropState.offsetY));
}

function desenharCropper() {
    const canvas = document.getElementById('cropperCanvas');
    if (!canvas || !cropState.img) return;

    const ctx = canvas.getContext('2d');
    const size = canvas.width;
    limitarOffsetsCropper();

    ctx.clearRect(0, 0, size, size);
    ctx.fillStyle = '#0d0d10';
    ctx.fillRect(0, 0, size, size);

    ctx.save();
    ctx.translate(size / 2 + cropState.offsetX, size / 2 + cropState.offsetY);
    ctx.rotate((cropState.rotationDeg * Math.PI) / 180);
    const scale = cropState.scaleBase * cropState.zoom;
    ctx.scale(scale, scale);
    ctx.drawImage(cropState.img, -cropState.img.width / 2, -cropState.img.height / 2);
    ctx.restore();

    // Máscara escura fora do círculo de recorte
    ctx.save();
    ctx.fillStyle = 'rgba(0, 0, 0, 0.56)';
    ctx.beginPath();
    ctx.rect(0, 0, size, size);
    ctx.arc(size / 2, size / 2, size / 2 - 12, 0, Math.PI * 2, true);
    ctx.fill('evenodd');

    // Borda guia circular
    ctx.strokeStyle = 'rgba(255, 255, 255, 0.85)';
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.arc(size / 2, size / 2, size / 2 - 12, 0, Math.PI * 2);
    ctx.stroke();
    ctx.restore();
}

function gerarBlobRecortado() {
    return new Promise((resolve, reject) => {
        if (!cropState.img) {
            reject(new Error('Nenhuma imagem carregada.'));
            return;
        }

        const outSize = 512;
        const previewSize = 320;
        const ratio = outSize / (previewSize - 24); // corresponde à área visível dentro do círculo

        const outCanvas = document.createElement('canvas');
        outCanvas.width = outSize;
        outCanvas.height = outSize;
        const ctx = outCanvas.getContext('2d');

        ctx.fillStyle = '#111111';
        ctx.fillRect(0, 0, outSize, outSize);

        ctx.save();
        ctx.translate(outSize / 2 + cropState.offsetX * ratio, outSize / 2 + cropState.offsetY * ratio);
        ctx.rotate((cropState.rotationDeg * Math.PI) / 180);
        const scale = cropState.scaleBase * cropState.zoom * ratio;
        ctx.scale(scale, scale);
        ctx.drawImage(cropState.img, -cropState.img.width / 2, -cropState.img.height / 2);
        ctx.restore();

        outCanvas.toBlob(
            blob => (blob ? resolve(blob) : reject(new Error('Falha ao processar imagem.'))),
            'image/jpeg',
            0.9
        );
    });
}

function inicializarEventosCropper() {
    const stage = document.getElementById('cropperStage');
    if (!stage) return;

    const getCanvasScaleFactor = () => {
        const rect = stage.getBoundingClientRect();
        return rect.width > 0 ? 320 / rect.width : 1;
    };

    stage.addEventListener('pointerdown', function (e) {
        if (!cropState.img) return;
        cropState.dragging = true;
        cropState.lastX = e.clientX;
        cropState.lastY = e.clientY;
        stage.setPointerCapture(e.pointerId);
    });

    stage.addEventListener('pointermove', function (e) {
        if (!cropState.dragging || !cropState.img) return;
        const factor = getCanvasScaleFactor();
        cropState.offsetX += (e.clientX - cropState.lastX) * factor;
        cropState.offsetY += (e.clientY - cropState.lastY) * factor;
        cropState.lastX = e.clientX;
        cropState.lastY = e.clientY;
        desenharCropper();
    });

    const encerrarArraste = () => { cropState.dragging = false; };
    stage.addEventListener('pointerup', encerrarArraste);
    stage.addEventListener('pointercancel', encerrarArraste);

    stage.addEventListener('wheel', function (e) {
        if (!cropState.img) return;
        e.preventDefault();
        const delta = e.deltaY < 0 ? 0.08 : -0.08;
        const novoZoom = Math.min(3, Math.max(1, cropState.zoom + delta));
        cropState.zoom = Number(novoZoom.toFixed(2));
        $('#cropperZoom').val(String(cropState.zoom));
        $('#cropperZoomValor').text(`${Math.round(cropState.zoom * 100)}%`);
        desenharCropper();
    }, { passive: false });

    $('#cropperZoom').on('input', function () {
        cropState.zoom = Number($(this).val());
        $('#cropperZoomValor').text(`${Math.round(cropState.zoom * 100)}%`);
        desenharCropper();
    });

    $('#btnGirarFoto').on('click', function () {
        if (!cropState.img) return;
        cropState.rotationDeg = (cropState.rotationDeg + 90) % 360;
        desenharCropper();
    });

    $('#btnResetarRecorte').on('click', function () {
        resetarCropState();
        desenharCropper();
    });

    $('#btnConfirmarFoto').on('click', async function () {
        await enviarFotoRecortada();
    });
}

async function enviarFotoRecortada() {
    const $btn = $('#btnConfirmarFoto');
    try {
        $btn.prop('disabled', true).text('Enviando...');
        const blob = await gerarBlobRecortado();
        const formData = new FormData();
        formData.append('file', blob, 'perfil.jpg');

        const response = await Usuarios_UploadFotoPerfil(formData);
        const novaFoto = response?.dados?.url || response?.url;

        usuarioAtual.fotoPerfil = novaFoto;
        salvarSessaoUsuario(usuarioAtual);
        window.dispatchEvent(new Event('auth-changed'));
        preencherDadosPerfil(usuarioAtual);

        modalRecorte?.hide();
        await alertaRetorno(response, 'Foto de perfil atualizada com sucesso!');
    } catch (erro) {
        if (erro?.status === 401) {
            modalRecorte?.hide();
            await alertaAviso('Sua sessão expirou. Faça login novamente.');
            window.location.href = '/entrar';
            return;
        }
        await alertaRetornoErro(erro, 'Não foi possível enviar a foto de perfil.');
    } finally {
        $btn.prop('disabled', false).text('Confirmar e salvar');
    }
}

/* ===== Horários Fixos ===== */
async function carregarServicosFixo() {
    try {
        const servicos = await Servicos_ListarAtivos();
        const $select = $('#hfServico');
        $select.empty();

        if (!servicos || servicos.length === 0) {
            $select.append('<option value="">Nenhum serviço ativo</option>');
            return;
        }

        servicos.forEach(s => {
            $select.append(`<option value="${s.id}">${escapeHtml(s.nome)}</option>`);
        });
    } catch (erro) {
        console.error(erro);
        $('#hfServico').html('<option value="">Erro ao carregar serviços</option>');
    }
}

async function incluirHorarioFixo() {
    const $btn = $('#btnAdicionarHf');
    const servicoId = Number($('#hfServico').val());
    const horario = $('#hfHorario').val();
    const repetirACadaSemanas = Number($('#hfSemanas').val());

    if (!servicoId || !horario || !repetirACadaSemanas) {
        await alertaAviso('Preencha serviço, dia, horário e frequência.');
        return;
    }

    const payload = {
        servicoId,
        diaDaSemana: Number($('#hfDiaSemana').val()),
        horario: horario.length === 5 ? `${horario}:00` : horario,
        repetirACadaSemanas
    };

    try {
        $btn.prop('disabled', true).text('Salvando...');
        const resposta = await HorariosFixos_Incluir(payload);
        $('#formHorarioFixo')[0].reset();
        $('#hfSemanas').val('1');
        await carregarHorariosFixos();
        await alertaRetorno(resposta, 'Horário fixo criado com sucesso!');
    } catch (erro) {
        if (erro?.status === 401) {
            await alertaAviso('Sua sessão expirou. Faça login novamente.');
            window.location.href = '/entrar';
            return;
        }
        await alertaRetornoErro(erro, 'Não foi possível criar o horário fixo.');
    } finally {
        $btn.prop('disabled', false).text('Adicionar horário fixo');
    }
}

async function carregarHorariosFixos() {
    const $lista = $('#listaHorariosFixos');

    try {
        const horarios = await HorariosFixos_Listar();
        $lista.empty();

        if (!horarios || horarios.length === 0) {
            $lista.append('<li class="list-group-item text-muted">Nenhum horário fixo cadastrado.</li>');
            return;
        }

        const dias = ['Domingo', 'Segunda-feira', 'Terça-feira', 'Quarta-feira', 'Quinta-feira', 'Sexta-feira', 'Sábado'];

        horarios.forEach(h => {
            const diaNome = dias[Number(h.diaDaSemana)] || 'Dia inválido';
            const horaFmt = escapeHtml(String(h.horario || '').substring(0, 5));

            $lista.append(`
                <li class="list-group-item d-flex justify-content-between align-items-center gap-2 flex-wrap">
                    <div>
                        <strong>${escapeHtml(h.servico)}</strong> — ${escapeHtml(diaNome)} às ${horaFmt}
                        <div class="small text-muted">Repete a cada ${Number(h.repetirACadaSemanas)} semana(s)</div>
                    </div>
                    <button type="button" class="btn btn-sm btn-outline-danger" data-excluir-hf-id="${Number(h.id)}">
                        Remover
                    </button>
                </li>
            `);
        });

        $('[data-excluir-hf-id]').off('click').on('click', async function () {
            await excluirHorarioFixo(Number($(this).data('excluir-hf-id')));
        });
    } catch (erro) {
        if (erro?.status === 401) {
            return;
        }
        $lista.html('<li class="list-group-item text-danger">Erro ao carregar horários fixos.</li>');
    }
}

async function excluirHorarioFixo(id) {
    const confirmado = await alertaConfirmacao({
        titulo: 'Remover horário fixo',
        texto: 'Deseja realmente remover este agendamento recorrente?',
        textoConfirmar: 'Remover',
        perigoso: true
    });

    if (!confirmado) {
        return;
    }

    try {
        const resposta = await HorariosFixos_Excluir(id);
        await carregarHorariosFixos();
        await alertaRetorno(resposta, 'Horário fixo removido com sucesso.');
    } catch (erro) {
        await alertaRetornoErro(erro, 'Não foi possível remover o horário fixo.');
    }
}
