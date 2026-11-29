$(document).ready(function () {
    redirecionarSeJaAutenticado();
    applyPhoneMask('#cadastroTelefone');

    $('#loginForm').on('submit', async function (event) {
        event.preventDefault();
        await fazerLogin();
    });

    $('#cadastroForm').on('submit', async function (event) {
        event.preventDefault();
        await criarConta();
    });
});

async function fazerLogin() {
    const $btn = $('#loginForm button[type="submit"]');
    const usuario = $('#loginUsuario').val().trim();
    const senha = $('#loginSenha').val().trim();

    if (!usuario || !senha) {
        exibirMensagem('#mensagemAuth', 'Informe usuário e senha.', false);
        return;
    }

    try {
        $btn.prop('disabled', true);
        await autenticarERedirecionar(usuario, senha);
    } catch (erro) {
        const mensagem = erro.responseJSON || erro.responseText || 'Não foi possível realizar o login.';
        exibirMensagem('#mensagemAuth', mensagem, false);
    } finally {
        $btn.prop('disabled', false);
    }
}

async function autenticarERedirecionar(usuario, senha) {
    const payload = { usuario, senha };
    const dadosUsuario = await Usuarios_Logar(payload);

    salvarSessaoUsuario(dadosUsuario);
    window.dispatchEvent(new Event('auth-changed'));

    if (isUsuarioAdmin(dadosUsuario)) {
        window.location.href = '/admin';
        return;
    }

    window.location.href = '/';
}

async function criarConta() {
    const $btn = $('#cadastroForm button[type="submit"]');
    const payload = {
        nome: $('#cadastroUsuario').val().trim(),
        numeroTelefone: $('#cadastroTelefone').val().trim(),
        senha: $('#cadastroSenha').val().trim()
    };

    if (!payload.nome || !payload.numeroTelefone || !payload.senha) {
        exibirMensagem('#mensagemAuth', 'Preencha os campos obrigatórios para criar sua conta.', false);
        return;
    }

    try {
        $btn.prop('disabled', true);
        await Usuarios_Cadastrar(payload);

        try {
            await autenticarERedirecionar(payload.nome, payload.senha);
        } catch {
            exibirMensagem('#mensagemAuth', 'Conta criada com sucesso! Faça seu login.', true);
            $('#login-tab').trigger('click');
            $('#loginUsuario').val(payload.nome);
            $('#loginSenha').val('').trigger('focus');
        }
    } catch (erro) {
        const mensagem = erro.responseJSON || erro.responseText || 'Não foi possível concluir o cadastro.';
        exibirMensagem('#mensagemAuth', mensagem, false);
    } finally {
        $btn.prop('disabled', false);
    }
}

function redirecionarSeJaAutenticado() {
    const usuario = getUsuarioLogado();
    if (!usuario) {
        return;
    }

    window.location.replace(isUsuarioAdmin(usuario) ? '/admin' : '/');
}
