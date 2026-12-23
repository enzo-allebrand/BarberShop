// maxAgeSegundos opcional: sem ele o cookie some ao fechar o navegador.
function SetCookie(name, value, maxAgeSegundos) {
    const secure = window.location.protocol === 'https:' ? '; Secure' : '';
    const maxAge = Number.isFinite(maxAgeSegundos) ? `; max-age=${Math.max(0, Math.floor(maxAgeSegundos))}` : '';
    document.cookie = `${name}=${encodeURIComponent(value || '')}; path=/; SameSite=Lax${maxAge}${secure}`;
}

function GetCookie(name) {
    const nameEQ = name + '=';
    const ca = document.cookie.split(';');
    for (let i = 0; i < ca.length; i++) {
        let c = ca[i];
        while (c.charAt(0) === ' ') c = c.substring(1, c.length);
        if (c.indexOf(nameEQ) === 0) return decodeURIComponent(c.substring(nameEQ.length, c.length));
    }
    return null;
}

function DeleteCookie(name) {
    document.cookie = `${name}=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/; SameSite=Lax`;
}
