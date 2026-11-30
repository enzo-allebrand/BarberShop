// Configuração do front vinda do servidor (ApiBaseUrl) pelo atributo data-api-base desta própria tag.
// Sem script inline por causa da Content-Security-Policy (script-src 'self').
(function () {
    var script = document.currentScript;
    window.APP_CONFIG = {
        apiBase: (script && script.getAttribute('data-api-base')) || ''
    };
})();
