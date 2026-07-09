/* AspiraHub — shared auth-layout behaviour: theme persistence + toggle. */
(function () {
    var root = document.documentElement;
    var saved = null;
    try { saved = localStorage.getItem('ah-theme'); } catch (e) { /* private mode */ }
    if (saved === 'light') { root.setAttribute('data-theme', 'light'); }

    window.toggleTheme = function () {
        var isLight = root.getAttribute('data-theme') === 'light';
        root.setAttribute('data-theme', isLight ? 'dark' : 'light');
        try { localStorage.setItem('ah-theme', isLight ? 'dark' : 'light'); } catch (e) { /* ignore */ }
    };

    /* Password show/hide toggle used across every auth form field. */
    window.toggleEye = function (inputId, btn) {
        var input = document.getElementById(inputId);
        if (!input) return;
        var showing = input.type === 'text';
        input.type = showing ? 'password' : 'text';
        if (btn) btn.classList.toggle('is-showing', !showing);
    };

    /* Lightweight toast used by ShowKey.cshtml (copyKey) and similar
       one-off confirmations. Reuses a single element across calls. */
    window.showToast = function (message) {
        var el = document.getElementById('ahToast');
        if (!el) {
            el = document.createElement('div');
            el.id = 'ahToast';
            el.className = 'ah-toast';
            document.body.appendChild(el);
        }
        el.textContent = message;
        el.classList.add('show');
        clearTimeout(window.__ahToastTimer);
        window.__ahToastTimer = setTimeout(function () { el.classList.remove('show'); }, 2400);
    };
})();
