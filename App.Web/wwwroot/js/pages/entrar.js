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
        await alertaAviso('Informe usuário e senha.');
        return;
    }

    try {
        $btn.prop('disabled', true).text('Entrando...');
        await autenticarERedirecionar(usuario, senha);
    } catch (erro) {
        await alertaRetornoErro(erro, 'Não foi possível realizar o login.');
    } finally {
        $btn.prop('disabled', false).text('Entrar');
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
        await alertaAviso('Preencha todos os campos obrigatórios para criar sua conta.');
        return;
    }

    if (payload.senha.length < 6) {
        await alertaAviso('A senha deve ter pelo menos 6 caracteres.');
        return;
    }

    try {
        $btn.prop('disabled', true).text('Criando conta...');
        await Usuarios_Cadastrar(payload);

        try {
            await autenticarERedirecionar(payload.nome, payload.senha);
        } catch {
            await alertaSucesso('Conta criada com sucesso! Faça seu login para continuar.');
            $('#login-tab').trigger('click');
            $('#loginUsuario').val(payload.nome);
            $('#loginSenha').val('').trigger('focus');
        }
    } catch (erro) {
        await alertaRetornoErro(erro, 'Não foi possível concluir o cadastro.');
    } finally {
        $btn.prop('disabled', false).text('Criar conta');
    }
}

function redirecionarSeJaAutenticado() {
    const usuario = getUsuarioLogado();
    if (!usuario) {
        return;
    }

    window.location.replace(isUsuarioAdmin(usuario) ? '/admin' : '/');
}
