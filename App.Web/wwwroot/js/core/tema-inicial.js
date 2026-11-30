// Aplica o tema salvo antes de a página pintar (carregado de forma síncrona no <head>, sem piscar).
// Fica em arquivo próprio (não inline) por causa da Content-Security-Policy (script-src 'self').
(function () {
    try {
        var saved = localStorage.getItem('barbershop-theme');
        var theme = (saved === 'light' || saved === 'dark') ? saved : 'dark';
        document.documentElement.setAttribute('data-theme', theme);
        document.documentElement.setAttribute('data-bs-theme', theme);
    } catch (e) {
        document.documentElement.setAttribute('data-theme', 'dark');
        document.documentElement.setAttribute('data-bs-theme', 'dark');
    }
})();
